using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Abp.Domain.Repositories;
using Abp.Domain.Services;
using HCMv3.SystemSettings;
using HCMv3.SystemSettings.Services;
using Microsoft.EntityFrameworkCore;

namespace HCMv3.PerformanceManagement.Review;

/// <summary>Recalculates a reviewer's and an appraisal's averages after a rating changes.</summary>
public interface IPAEmployeeScoreCalculator : IDomainService
{
    /// <summary>
    /// Legacy <c>PAEmployee.UpdateAverageRating</c> for one reviewer, then the appraisal's overall, peer and
    /// employee averages.
    /// </summary>
    Task UpdateAverageRatingAsync(int reviewerId);
}

/// <summary>
/// Legacy <c>PAEmployee.UpdateAverageRating</c>, in one place so the self-service review screen scores a
/// rating exactly as the admin grid does: two copies of this would be two formulas the day one of them was
/// edited.
///
/// <para>
/// All three <see cref="ManageAppraisalSettings"/> modes: marks off (KPI-weighted rating codes), marks
/// scored against ratings (weighted marks against the highest rating code), marks scored against KPI
/// weight (marks summed).
/// </para>
/// </summary>
public class PAEmployeeScoreCalculator : HCMv3DomainServiceBase, IPAEmployeeScoreCalculator
{
    private readonly IRepository<PAEmployeeRating> _ratingRepository;
    private readonly IRepository<PAEmployeeReviewer> _reviewerRepository;
    private readonly IRepository<PAEmployee> _paEmployeeRepository;
    private readonly IRepository<PARating> _paRatingRepository;
    private readonly ISysSettingsAccessor _sysSettingsAccessor;

    public PAEmployeeScoreCalculator(
        IRepository<PAEmployeeRating> ratingRepository,
        IRepository<PAEmployeeReviewer> reviewerRepository,
        IRepository<PAEmployee> paEmployeeRepository,
        IRepository<PARating> paRatingRepository,
        ISysSettingsAccessor sysSettingsAccessor)
    {
        _ratingRepository = ratingRepository;
        _reviewerRepository = reviewerRepository;
        _paEmployeeRepository = paEmployeeRepository;
        _paRatingRepository = paRatingRepository;
        _sysSettingsAccessor = sysSettingsAccessor;
    }

    public async Task UpdateAverageRatingAsync(int reviewerId)
    {
        var reviewer = await _reviewerRepository.FirstOrDefaultAsync(reviewerId);
        if (reviewer == null)
        {
            return;
        }

        var ratings = await _ratingRepository.GetAll()
            .Include(r => r.PAEmployeeDetail)
            .Where(r => r.PAEmployeeReviewerId == reviewerId)
            .ToListAsync();

        var scale = await LoadRatingScaleAsync();

        var appraisalSettings = await _sysSettingsAccessor.GetAppraisalSettingsAsync();
        if (appraisalSettings != null && appraisalSettings.EnableMarksInPAReview)
        {
            // Legacy's "Marks enabled" branch stops at the reviewer: the appraisal's overall, peer and
            // employee averages are written only while marks are off, and are hidden while they are on.
            UpdateMarksBasedAverages(reviewer, ratings, appraisalSettings.MarksOn, scale);
            await _reviewerRepository.UpdateAsync(reviewer);
            await CurrentUnitOfWork.SaveChangesAsync();
            return;
        }

        UpdateRatingBasedAverages(reviewer, ratings, scale);
        await _reviewerRepository.UpdateAsync(reviewer);
        await CurrentUnitOfWork.SaveChangesAsync();

        await UpdatePAEmployeeAveragesAsync(reviewer.PAEmployeeId, scale);
    }

    /// <summary>
    /// Legacy "Marks not enabled" branch, per reviewer. The score is the KPI-weighted rating: each rated
    /// line's weight over the highest rating code, times its own code, scaled back to the rating range (so
    /// with weights adding to 100 it is the weighted average code). The average rating is the plain average
    /// of the codes over ALL the reviewer's lines -- an unrated line counts as zero, as legacy -- rounded and
    /// then matched to the highest rating at or below it.
    /// </summary>
    private static void UpdateRatingBasedAverages(
        PAEmployeeReviewer reviewer,
        List<PAEmployeeRating> ratings,
        RatingScale scale)
    {
        if (ratings.Count == 0)
        {
            reviewer.AverageScore = 0;
            reviewer.AverageRatingId = null;
            return;
        }

        double totalRatingCodes = 0;
        double calculatedScore = 0;
        foreach (var line in ratings.Where(r => r.RatingId != null))
        {
            if (!scale.TryGetCode(line.RatingId.Value, out var code))
            {
                continue;
            }

            totalRatingCodes += code;
            if (scale.MaxCode != 0)
            {
                calculatedScore += ((line.PAEmployeeDetail?.Weight ?? 0) / scale.MaxCode) * code;
            }
        }

        var averageRating = Math.Round(totalRatingCodes / ratings.Count);
        reviewer.AverageScore = Math.Round((calculatedScore / 100) * scale.MaxCode, 2);
        reviewer.AverageRatingId = scale.HighestAtOrBelow(averageRating);
    }

    /// <summary>
    /// Legacy "Marks enabled" branches. Against ratings: each line's marks are weighted by its KPI weight over
    /// the highest rating code, and the reviewer's score is that total scaled back to the rating range;
    /// against weight: the reviewer's total marks are simply summed. Legacy set no average rating in either
    /// branch (that assignment was commented out), so it is left untouched here too.
    /// </summary>
    private static void UpdateMarksBasedAverages(
        PAEmployeeReviewer reviewer,
        List<PAEmployeeRating> ratings,
        MarksOn marksOn,
        RatingScale scale)
    {
        var totalMarks = ratings.Sum(r => r.Marks);
        reviewer.TotalMarks = totalMarks;

        if (marksOn != MarksOn.Ratings)
        {
            return;
        }

        if (ratings.Count == 0)
        {
            reviewer.AverageScore = 0;
            reviewer.AverageRatingId = null;
            return;
        }

        double calculatedScore = 0;
        if (scale.MaxCode != 0)
        {
            calculatedScore = ratings.Sum(r => ((r.PAEmployeeDetail?.Weight ?? 0) / scale.MaxCode) * r.Marks);
        }

        reviewer.AverageScore = Math.Round((calculatedScore / 100) * scale.MaxCode, 2);
    }

    /// <summary>
    /// Legacy overall, peer and employee averages. Overall is the mean of every reviewer's score, peer the
    /// mean of everyone's but the appraisee's own, each with the highest rating at or below the rounded mean;
    /// the employee's pair is copied from their own reviewer row.
    /// </summary>
    private async Task UpdatePAEmployeeAveragesAsync(int paEmployeeId, RatingScale scale)
    {
        // The appraisal is rated WHILE it is in flight, which is exactly when ApprovedOnly hides it. Without
        // this the averages of every appraisal still under review would silently never be written --
        // legacy updated them on every rating save, whatever the request's status.
        PAEmployee paEmployee;
        using (CurrentUnitOfWork.DisableFilter(HCMv3DataFilters.ApprovedOnly))
        {
            paEmployee = await _paEmployeeRepository.FirstOrDefaultAsync(paEmployeeId);
        }

        if (paEmployee == null)
        {
            return;
        }

        var reviewers = await _reviewerRepository.GetAll()
            .Where(r => r.PAEmployeeId == paEmployeeId)
            .ToListAsync();

        if (reviewers.Count > 0)
        {
            var overall = reviewers.Sum(r => r.AverageScore) / reviewers.Count;
            paEmployee.OverallAverageScore = Math.Round(overall, 2);
            paEmployee.OverallAverageRatingId = scale.HighestAtOrBelow(Math.Round(overall));
        }
        else
        {
            paEmployee.OverallAverageScore = 0;
            paEmployee.OverallAverageRatingId = null;
        }

        var peerReviewers = reviewers.Where(r => r.EmployeeId != paEmployee.EmployeeId).ToList();
        if (peerReviewers.Count > 0)
        {
            var peer = peerReviewers.Sum(r => r.AverageScore) / peerReviewers.Count;
            paEmployee.PeerAverageScore = Math.Round(peer, 2);
            paEmployee.PeerAverageRatingId = scale.HighestAtOrBelow(Math.Round(peer));
        }
        else
        {
            paEmployee.PeerAverageScore = 0;
            paEmployee.PeerAverageRatingId = null;
        }

        var employeeReviewer = reviewers.FirstOrDefault(r => r.EmployeeId == paEmployee.EmployeeId);
        paEmployee.EmployeeAverageScore = employeeReviewer?.AverageScore ?? 0;
        paEmployee.EmployeeAverageRatingId = employeeReviewer?.AverageRatingId;

        await _paEmployeeRepository.UpdateAsync(paEmployee);
        await CurrentUnitOfWork.SaveChangesAsync();
    }

    /// <summary>Every rating with a numeric code; legacy read the whole rating table for both lookups.</summary>
    private async Task<RatingScale> LoadRatingScaleAsync()
    {
        var rows = await _paRatingRepository.GetAll()
            .Select(r => new { r.Id, r.Code })
            .ToListAsync();

        return new RatingScale(rows
            .Where(r => int.TryParse(r.Code, out _))
            .ToDictionary(r => r.Id, r => int.Parse(r.Code)));
    }

    private sealed class RatingScale
    {
        private readonly Dictionary<int, int> _codeById;

        public RatingScale(Dictionary<int, int> codeById)
        {
            _codeById = codeById;
            MaxCode = codeById.Count == 0 ? 0 : codeById.Values.Max();
        }

        /// <summary>The highest rating code, legacy's <c>maxRating</c>; 0 when no rating is defined.</summary>
        public int MaxCode { get; }

        public bool TryGetCode(int ratingId, out int code) => _codeById.TryGetValue(ratingId, out code);

        /// <summary>The rating with the highest code that does not exceed <paramref name="value"/>.</summary>
        public int? HighestAtOrBelow(double value)
        {
            return _codeById
                .Where(r => r.Value <= value)
                .OrderByDescending(r => r.Value)
                .Select(r => (int?)r.Key)
                .FirstOrDefault();
        }
    }
}
