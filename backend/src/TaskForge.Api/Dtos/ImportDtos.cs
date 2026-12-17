using System.ComponentModel.DataAnnotations;

namespace TaskForge.Api.Dtos;

/// <summary>İçe aktarım kaynak formatı (başlıklardan otomatik algılanır).</summary>
public enum ImportSource
{
    Jira = 0,
    Trello = 1,
    Linear = 2,
    Asana = 3,
    Generic = 4,
}

/// <summary>Mantıksal alanlar ile CSV başlıkları arasındaki eşleme.</summary>
public record ImportMappingDto(
    string? Title,
    string? Description,
    string? Status,
    string? Priority,
    string? Assignee,
    string? Labels,
    string? DueDate);

/// <summary>Önizleme: algılanan kaynak, eşleme, satır sayısı ve örnek satırlar.</summary>
public record ImportPreviewDto(
    ImportSource Source,
    ImportMappingDto Mapping,
    int RowCount,
    List<Dictionary<string, string>> SampleRows,
    List<string> Warnings);

/// <summary>İçe aktarım isteği: ham CSV içeriği + hedef workspace/proje.</summary>
public class ImportRequest
{
    [Required]
    public int WorkspaceId { get; set; }

    [Required]
    public int ProjectId { get; set; }

    /// <summary>Orijinal dosya adı (algılamada ve logda kullanılır).</summary>
    [MaxLength(260)]
    public string? FileName { get; set; }

    /// <summary>CSV metni (maks ~2 MB).</summary>
    [Required]
    public string Content { get; set; } = string.Empty;
}

/// <summary>İçe aktarım sonucu özeti.</summary>
public record ImportResultDto(
    int Created,
    int Skipped,
    int UnmatchedAssignees,
    int TagsCreated,
    List<string> Errors);