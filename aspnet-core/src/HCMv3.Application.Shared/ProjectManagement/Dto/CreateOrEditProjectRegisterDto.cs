using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;

namespace HCMv3.ProjectManagement.Dto;

/// <summary>
/// Create/Update input DTO for <see cref="ProjectRegister"/>. <c>Id == null</c> means create; otherwise
/// update.
/// </summary>
public class CreateOrEditProjectRegisterDto
{
    public int? Id { get; set; }

    [Required]
    public int EmployeeId { get; set; }

    [Required]
    public DateTime Period { get; set; }

    /// <summary>
    /// The register's detail lines, saved with the header. Null leaves the saved lines as they are (sent that
    /// way to a user who may not see them); a list makes the saved lines match it.
    /// </summary>
    public List<ProjectRegisterLineDto> Details { get; set; }
}
