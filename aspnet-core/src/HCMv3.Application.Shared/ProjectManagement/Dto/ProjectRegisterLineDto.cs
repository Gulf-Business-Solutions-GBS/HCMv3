using System.ComponentModel.DataAnnotations;

namespace HCMv3.ProjectManagement.Dto;

/// <summary>
/// One Project Register Detail line, read and saved together with its <see cref="ProjectRegister"/> header
/// (as in the legacy HRMS, where the details were an aggregated grid inside the register). A line with no
/// <see cref="Id"/> is new.
/// </summary>
public class ProjectRegisterLineDto
{
    public int? Id { get; set; }

    [Range(1, int.MaxValue)]
    public int ProjectId { get; set; }

    /// <summary>Display only; ignored on save.</summary>
    public string ProjectName { get; set; }

    [Range(1, int.MaxValue)]
    public int WageTypeId { get; set; }

    /// <summary>Display only; ignored on save.</summary>
    public string WageTypeName { get; set; }

    public double Number { get; set; }

    public double Amount { get; set; }
}
