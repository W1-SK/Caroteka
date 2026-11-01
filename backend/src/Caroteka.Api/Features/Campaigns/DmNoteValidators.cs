using Caroteka.Api.Infrastructure.Paging;
using Caroteka.Domain.Campaigns;
using FluentValidation;

namespace Caroteka.Api.Features.Campaigns;

public sealed class DmNotesQuery : PageQuery
{
}

public sealed class DmNotesQueryValidator : AbstractValidator<DmNotesQuery>
{
    private static readonly string[] AllowedSortFields = ["createdAt", "updatedAt", "title"];

    public DmNotesQueryValidator()
    {
        Include(new PageQueryValidator());

        RuleFor(q => q.SortBy)
            .Must(sortBy => AllowedSortFields.Contains(sortBy!, StringComparer.OrdinalIgnoreCase))
            .WithMessage($"'sortBy' must be one of: {string.Join(", ", AllowedSortFields)}.")
            .When(q => !string.IsNullOrWhiteSpace(q.SortBy));
    }
}

public sealed class CreateDmNoteRequestValidator : AbstractValidator<CreateDmNoteRequest>
{
    public CreateDmNoteRequestValidator()
    {
        RuleFor(r => r.Title).NotEmpty().MaximumLength(DmNote.TitleMaxLength);
        RuleFor(r => r.Content).NotNull().MaximumLength(DmNote.ContentMaxLength);
        RuleFor(r => r.Visibility).NotEmpty().MaximumLength(32);
        RuleFor(r => r)
            .Must(r => DmNote.TryParseVisibility(r.Visibility, r.SharedWithUserId, out _))
            .WithName(nameof(CreateDmNoteRequest.Visibility))
            .WithMessage("Visibility must be 'DmOnly', 'Public', 'SharedWithPlayer' (with sharedWithUserId), or 'Shared'.");
    }
}

public sealed class UpdateDmNoteRequestValidator : AbstractValidator<UpdateDmNoteRequest>
{
    public UpdateDmNoteRequestValidator()
    {
        RuleFor(r => r.Title).NotEmpty().MaximumLength(DmNote.TitleMaxLength);
        RuleFor(r => r.Content).NotNull().MaximumLength(DmNote.ContentMaxLength);
        RuleFor(r => r.Visibility).NotEmpty().MaximumLength(32);
        RuleFor(r => r)
            .Must(r => DmNote.TryParseVisibility(r.Visibility, r.SharedWithUserId, out _))
            .WithName(nameof(UpdateDmNoteRequest.Visibility))
            .WithMessage("Visibility must be 'DmOnly', 'Public', 'SharedWithPlayer' (with sharedWithUserId), or 'Shared'.");
    }
}
