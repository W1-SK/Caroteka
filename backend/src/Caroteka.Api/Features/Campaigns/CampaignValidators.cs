using Caroteka.Api.Infrastructure.Paging;
using Caroteka.Domain.Campaigns;
using FluentValidation;

namespace Caroteka.Api.Features.Campaigns;

public sealed class CampaignsQuery : PageQuery
{
    public string? Search { get; set; }
}

public sealed class CampaignsQueryValidator : AbstractValidator<CampaignsQuery>
{
    private static readonly string[] AllowedSortFields = ["updatedAt", "createdAt", "name"];

    public CampaignsQueryValidator()
    {
        Include(new PageQueryValidator());

        RuleFor(q => q.Search)
            .MaximumLength(100)
            .When(q => q.Search is not null);

        RuleFor(q => q.SortBy)
            .Must(sortBy => AllowedSortFields.Contains(sortBy!, StringComparer.OrdinalIgnoreCase))
            .WithMessage($"'sortBy' must be one of: {string.Join(", ", AllowedSortFields)}.")
            .When(q => !string.IsNullOrWhiteSpace(q.SortBy));
    }
}

public sealed class CreateCampaignRequestValidator : AbstractValidator<CreateCampaignRequest>
{
    public CreateCampaignRequestValidator()
    {
        RuleFor(r => r.Name).NotEmpty().MaximumLength(Campaign.NameMaxLength);
        RuleFor(r => r.Description).MaximumLength(Campaign.DescriptionMaxLength);
        RuleFor(r => r.Setting).MaximumLength(Campaign.SettingMaxLength).When(r => r.Setting is not null);
    }
}

public sealed class UpdateCampaignRequestValidator : AbstractValidator<UpdateCampaignRequest>
{
    public UpdateCampaignRequestValidator()
    {
        RuleFor(r => r.Name).NotEmpty().MaximumLength(Campaign.NameMaxLength);
        RuleFor(r => r.Description).MaximumLength(Campaign.DescriptionMaxLength);
        RuleFor(r => r.Setting).MaximumLength(Campaign.SettingMaxLength).When(r => r.Setting is not null);
    }
}

public sealed class JoinCampaignRequestValidator : AbstractValidator<JoinCampaignRequest>
{
    public JoinCampaignRequestValidator()
    {
        RuleFor(r => r.InviteCode).NotEmpty().MaximumLength(Campaign.InviteCodeMaxLength);
        RuleFor(r => r.CharacterId)
            .Must(id => id != Guid.Empty)
            .When(r => r.CharacterId.HasValue)
            .WithMessage("CharacterId must be a valid non-empty GUID.");
    }
}

public sealed class UpdateDmStatEditsRequestValidator : AbstractValidator<UpdateDmStatEditsRequest>
{
    public UpdateDmStatEditsRequestValidator() =>
        RuleFor(r => r.AllowsDmStatEdits).NotNull();
}
