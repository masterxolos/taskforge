using System.ComponentModel.DataAnnotations;
using TaskForge.Api.Models;

namespace TaskForge.Api.Dtos;

public class CreateWorkspaceRequest
{
    [Required(ErrorMessage = "Name is required.")]
    [MaxLength(100)]
    public string Name { get; set; } = string.Empty;

    [MaxLength(500)]
    public string? Description { get; set; }
}

public class UpdateWorkspaceRequest
{
    [Required(ErrorMessage = "Name is required.")]
    [MaxLength(100)]
    public string Name { get; set; } = string.Empty;

    [MaxLength(500)]
    public string? Description { get; set; }
}

public record WorkspaceDto(
    int Id,
    string Name,
    string? Description,
    int OwnerId,
    string OwnerDisplayName,
    DateTime CreatedAt,
    WorkspaceRole MyRole,
    int MemberCount);

public record WorkspaceMemberDto(int UserId, string Email, string DisplayName, WorkspaceRole Role, DateTime JoinedAt);

public class AddMemberRequest
{
    [Required(ErrorMessage = "Email is required.")]
    [EmailAddress]
    public string Email { get; set; } = string.Empty;

    [Required]
    [EnumDataType(typeof(WorkspaceRole))]
    public WorkspaceRole Role { get; set; } = WorkspaceRole.Member;
}

public class UpdateMemberRequest
{
    [Required]
    [EnumDataType(typeof(WorkspaceRole))]
    public WorkspaceRole Role { get; set; } = WorkspaceRole.Member;
}