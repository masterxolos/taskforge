using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using TaskForge.Api.Auth;
using TaskForge.Api.Data;
using TaskForge.Api.Dtos;
using TaskForge.Api.Models;
using TaskForge.Api.Services;

namespace TaskForge.Api.Controllers;

[ApiController]
[Route("api/tags")]
[Authorize]
public class TagsController : ControllerBase
{
    private readonly AppDbContext _db;
    private readonly IWorkspaceAccessService _access;
    private readonly IActivityLogService _activity;

    public TagsController(AppDbContext db, IWorkspaceAccessService access, IActivityLogService activity)
    {
        _db = db;
        _access = access;
        _activity = activity;
    }

    /// <summary>Workspace etiketleri (kullanım sayılarıyla).</summary>
    [HttpGet]
    public async Task<ActionResult<List<TagDto>>> List([FromQuery] int workspaceId)
    {
        var userId = CurrentUser.GetId(User);
        await _access.EnsureMemberAsync(userId, workspaceId);

        var tags = await _db.Tags.AsNoTracking()
            .Where(t => t.WorkspaceId == workspaceId)
            .OrderBy(t => t.Name)
            .Select(t => new TagDto(t.Id, t.Name, t.Color, _db.TaskTags.Count(tt => tt.TagId == t.Id)))
            .ToListAsync();

        return Ok(tags);
    }

    [HttpPost]
    public async Task<ActionResult<TagDto>> Create(CreateTagRequest request)
    {
        var userId = CurrentUser.GetId(User);
        await _access.EnsureCanWriteAsync(userId, request.WorkspaceId);

        var name = request.Name.Trim();
        if (name.Length == 0) throw new BadRequestException("Name cannot be empty.");

        var duplicate = await _db.Tags.AnyAsync(t => t.WorkspaceId == request.WorkspaceId && t.Name.ToLower() == name.ToLower());
        if (duplicate) throw new ConflictException("A tag with this name already exists in the workspace.");

        var tag = new Tag
        {
            WorkspaceId = request.WorkspaceId,
            Name = name,
            Color = string.IsNullOrWhiteSpace(request.Color) ? "#8c8c8c" : request.Color,
        };
        _db.Tags.Add(tag);
        _activity.Log(request.WorkspaceId, ActivityAction.TagCreated, userId, details: new { name });
        await _db.SaveChangesAsync();

        return StatusCode(StatusCodes.Status201Created, new TagDto(tag.Id, tag.Name, tag.Color));
    }

    [HttpPut("{id:int}")]
    public async Task<ActionResult<TagDto>> Update(int id, UpdateTagRequest request)
    {
        var userId = CurrentUser.GetId(User);

        var tag = await _db.Tags.FirstOrDefaultAsync(t => t.Id == id);
        if (tag is null) throw new NotFoundException("Tag not found.");
        await _access.EnsureCanWriteAsync(userId, tag.WorkspaceId);

        var name = request.Name.Trim();
        if (name.Length == 0) throw new BadRequestException("Name cannot be empty.");

        var duplicate = await _db.Tags.AnyAsync(t => t.WorkspaceId == tag.WorkspaceId && t.Id != id && t.Name.ToLower() == name.ToLower());
        if (duplicate) throw new ConflictException("A tag with this name already exists in the workspace.");

        tag.Name = name;
        if (!string.IsNullOrWhiteSpace(request.Color)) tag.Color = request.Color;
        await _db.SaveChangesAsync();

        return Ok(new TagDto(tag.Id, tag.Name, tag.Color));
    }

    [HttpDelete("{id:int}")]
    public async Task<IActionResult> Delete(int id)
    {
        var userId = CurrentUser.GetId(User);

        var tag = await _db.Tags.FirstOrDefaultAsync(t => t.Id == id);
        if (tag is null) throw new NotFoundException("Tag not found.");
        await _access.EnsureCanWriteAsync(userId, tag.WorkspaceId);

        _activity.Log(tag.WorkspaceId, ActivityAction.TagDeleted, userId, details: new { name = tag.Name });
        _db.Tags.Remove(tag);
        await _db.SaveChangesAsync();
        return NoContent();
    }
}