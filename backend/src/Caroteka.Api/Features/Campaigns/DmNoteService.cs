using Caroteka.Api.Infrastructure.Errors;
using Caroteka.Api.Infrastructure.Paging;
using Caroteka.Api.Infrastructure.Persistence;
using Caroteka.Api.Infrastructure.Security;
using Caroteka.Domain;
using Caroteka.Domain.Campaigns;
using Microsoft.EntityFrameworkCore;

namespace Caroteka.Api.Features.Campaigns;

public sealed class DmNoteService(
    ApplicationDbContext db,
    IAccessPolicy accessPolicy,
    TimeProvider timeProvider)
{
    public async Task<PagedResult<DmNoteDto>> ListAsync(
        Guid campaignId,
        Guid callerUserId,
        DmNotesQuery query,
        CancellationToken cancellationToken)
    {
        var campaign = await db.Campaigns
            .AsNoTracking()
            .Include(c => c.Members)
            .FirstOrDefaultAsync(c => c.Id == campaignId, cancellationToken)
            ?? throw NotFoundException.For("Campaign");

        if (!accessPolicy.CanViewCampaign(campaign, callerUserId))
        {
            throw NotFoundException.For("Campaign");
        }

        var isDm = accessPolicy.CanManageCampaign(campaign, callerUserId);
        var notes = db.DmNotes
            .AsNoTracking()
            .Where(n => n.CampaignId == campaignId);

        if (!isDm)
        {
            notes = notes.Where(n =>
                n.Visibility == NoteVisibility.Public
                || (n.Visibility == NoteVisibility.SharedWithPlayer && n.RelatedUserId == callerUserId));
        }

        var desc = query.ResolvedSortOrder == SortOrder.Desc;
        var sorted = query.SortBy?.ToLowerInvariant() switch
        {
            "title" => (desc ? notes.OrderByDescending(n => n.Title) : notes.OrderBy(n => n.Title)).ThenBy(n => n.Id),
            "updatedat" => (desc ? notes.OrderByDescending(n => n.UpdatedAt) : notes.OrderBy(n => n.UpdatedAt)).ThenBy(n => n.Id),
            _ => (desc || query.SortOrder is null
                ? notes.OrderByDescending(n => n.CreatedAt)
                : notes.OrderBy(n => n.CreatedAt)).ThenBy(n => n.Id),
        };

        var total = await sorted.CountAsync(cancellationToken);
        var items = await sorted
            .Skip(query.Skip)
            .Take(query.ResolvedPageSize)
            .Select(n => new DmNoteDto
            {
                Id = n.Id,
                CampaignId = n.CampaignId,
                Title = n.Title,
                Content = n.Content,
                Visibility = n.Visibility.ToString(),
                SharedWithUserId = n.RelatedUserId,
                CreatedAt = n.CreatedAt,
                UpdatedAt = n.UpdatedAt,
            })
            .ToListAsync(cancellationToken);

        return PagedResult.Create(items, query, total);
    }

    public async Task<DmNoteDto> GetByIdAsync(
        Guid campaignId,
        Guid noteId,
        Guid callerUserId,
        CancellationToken cancellationToken)
    {
        var campaign = await db.Campaigns
            .AsNoTracking()
            .Include(c => c.Members)
            .FirstOrDefaultAsync(c => c.Id == campaignId, cancellationToken)
            ?? throw NotFoundException.For("Campaign");

        if (!accessPolicy.CanViewCampaign(campaign, callerUserId))
        {
            throw NotFoundException.For("Campaign");
        }

        var note = await db.DmNotes
            .AsNoTracking()
            .FirstOrDefaultAsync(n => n.Id == noteId && n.CampaignId == campaignId, cancellationToken)
            ?? throw NotFoundException.For("DM note");

        if (!accessPolicy.CanViewDmNote(campaign, note, callerUserId))
        {
            throw NotFoundException.For("DM note");
        }

        return ToDto(note);
    }

    public async Task<DmNoteDto> CreateAsync(
        Guid campaignId,
        Guid callerUserId,
        CreateDmNoteRequest request,
        CancellationToken cancellationToken)
    {
        var campaign = await db.Campaigns
            .Include(c => c.Members)
            .FirstOrDefaultAsync(c => c.Id == campaignId, cancellationToken)
            ?? throw NotFoundException.For("Campaign");

        if (!accessPolicy.CanManageCampaign(campaign, callerUserId))
        {
            throw NotFoundException.For("Campaign");
        }

        var now = timeProvider.GetUtcNow();
        var note = campaign.AddDmNote(callerUserId, request.Title, request.Content, now);
        ApplyVisibilityWithMembershipCheck(campaign, note, request.Visibility, request.SharedWithUserId, now);

        db.DmNotes.Add(note);
        await db.SaveChangesAsync(cancellationToken);

        return ToDto(note);
    }

    public async Task<DmNoteDto> UpdateAsync(
        Guid campaignId,
        Guid noteId,
        Guid callerUserId,
        UpdateDmNoteRequest request,
        CancellationToken cancellationToken)
    {
        var campaign = await db.Campaigns
            .Include(c => c.Members)
            .FirstOrDefaultAsync(c => c.Id == campaignId, cancellationToken)
            ?? throw NotFoundException.For("Campaign");

        if (!accessPolicy.CanManageCampaign(campaign, callerUserId))
        {
            throw NotFoundException.For("Campaign");
        }

        var note = await db.DmNotes
            .FirstOrDefaultAsync(n => n.Id == noteId && n.CampaignId == campaignId, cancellationToken)
            ?? throw NotFoundException.For("DM note");

        var now = timeProvider.GetUtcNow();
        note.UpdateContent(request.Title, request.Content, now);
        ApplyVisibilityWithMembershipCheck(campaign, note, request.Visibility, request.SharedWithUserId, now);

        await db.SaveChangesAsync(cancellationToken);
        return ToDto(note);
    }

    public async Task DeleteAsync(
        Guid campaignId,
        Guid noteId,
        Guid callerUserId,
        CancellationToken cancellationToken)
    {
        var campaign = await db.Campaigns
            .AsNoTracking()
            .FirstOrDefaultAsync(c => c.Id == campaignId, cancellationToken)
            ?? throw NotFoundException.For("Campaign");

        if (!accessPolicy.CanManageCampaign(campaign, callerUserId))
        {
            throw NotFoundException.For("Campaign");
        }

        var note = await db.DmNotes
            .FirstOrDefaultAsync(n => n.Id == noteId && n.CampaignId == campaignId, cancellationToken)
            ?? throw NotFoundException.For("DM note");

        db.DmNotes.Remove(note);
        await db.SaveChangesAsync(cancellationToken);
    }

    private static void ApplyVisibilityWithMembershipCheck(
        Campaign campaign,
        DmNote note,
        string rawVisibility,
        Guid? sharedWithUserId,
        DateTimeOffset now)
    {
        var resolved = DmNote.ParseVisibility(rawVisibility, sharedWithUserId);
        if (resolved == NoteVisibility.SharedWithPlayer
            && campaign.FindMember(sharedWithUserId!.Value) is null)
        {
            throw new DomainException("Target user must be an active member of the campaign.");
        }

        note.ApplyVisibility(rawVisibility, sharedWithUserId, now);
    }

    private static DmNoteDto ToDto(DmNote note) => new()
    {
        Id = note.Id,
        CampaignId = note.CampaignId,
        Title = note.Title,
        Content = note.Content,
        Visibility = note.Visibility.ToString(),
        SharedWithUserId = note.RelatedUserId,
        CreatedAt = note.CreatedAt,
        UpdatedAt = note.UpdatedAt,
    };
}
