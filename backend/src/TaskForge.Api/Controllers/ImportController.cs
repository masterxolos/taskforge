using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using TaskForge.Api.Auth;
using TaskForge.Api.Dtos;
using TaskForge.Api.Services;

namespace TaskForge.Api.Controllers;

/// <summary>Jira/Trello/Linear/Asana CSV dışa aktarımlarını içe aktarma (Ayarlar sayfası).</summary>
[ApiController]
[Route("api/import")]
[Authorize]
public class ImportController : ControllerBase
{
    private readonly IImportService _import;
    private readonly IWorkspaceAccessService _access;

    public ImportController(IImportService import, IWorkspaceAccessService access)
    {
        _import = import;
        _access = access;
    }

    /// <summary>CSV'yi analiz eder: algılanan kaynak, kolon eşlemesi, satır sayısı ve örnekler.</summary>
    [HttpPost("preview")]
    public async Task<ActionResult<ImportPreviewDto>> Preview(ImportRequest request)
    {
        var userId = CurrentUser.GetId(User);
        await _access.EnsureMemberAsync(userId, request.WorkspaceId);

        return Ok(await _import.PreviewAsync(request.Content));
    }

    /// <summary>CSV'deki görevleri hedef projeye aktarır (Admin/Member).</summary>
    [HttpPost]
    public async Task<ActionResult<ImportResultDto>> Run(ImportRequest request)
    {
        var userId = CurrentUser.GetId(User);
        await _access.EnsureCanWriteAsync(userId, request.WorkspaceId);

        return Ok(await _import.ExecuteAsync(userId, request));
    }
}