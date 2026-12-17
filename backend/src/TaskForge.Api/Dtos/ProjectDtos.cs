using System.ComponentModel.DataAnnotations;
using TaskForge.Api.Models;

namespace TaskForge.Api.Dtos;

public class CreateProjectRequest
{
    [Required]
    public int WorkspaceId { get; set; }

    [Required(ErrorMessage = "Name is required.")]
    [MaxLength(150)]
    public string Name { get; set; } = string.Empty;

    [MaxLength(2000)]
    public string? Description { get; set; }

    [RegularExpression("^#[0-9a-fA-F]{6}$", ErrorMessage = "Color must be a hex value like #1677ff.")]
    public string? Color { get; set; }
}

/// <summary>PUT için kısmi güncelleme: yalnızca gönderilen alanlar değişir.</summary>
public class UpdateProjectRequest
{
    [MaxLength(150)]
    public string? Name { get; set; }

    [MaxLength(2000)]
    public string? Description { get; set; }

    [RegularExpression("^#[0-9a-fA-F]{6}$", ErrorMessage = "Color must be a hex value like #1677ff.")]
    public string? Color { get; set; }

    public ProjectStatus? Status { get; set; }
}

public record ProjectDto(
    int Id,
    int WorkspaceId,
    string Name,
    string? Description,
    string Color,
    ProjectStatus Status,
    DateTime CreatedAt,
    DateTime UpdatedAt,
    int TotalTasks,
    int DoneTasks);