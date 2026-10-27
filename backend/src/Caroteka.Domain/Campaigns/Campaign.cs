namespace Caroteka.Domain.Campaigns;

public sealed class Campaign
{
    public const int NameMaxLength = 150;
    public const int DescriptionMaxLength = 4000;
    public const int SettingMaxLength = 200;
    public const int InviteCodeMaxLength = 32;

    private readonly List<CampaignMember> _members = [];
    private readonly List<DmNote> _dmNotes = [];

    private Campaign()
    {
    }

    public Guid Id { get; private set; }

    public Guid DungeonMasterUserId { get; private set; }

    public string Name { get; private set; } = string.Empty;

    public string Description { get; private set; } = string.Empty;

    public string Setting { get; private set; } = string.Empty;

    public string InviteCode { get; private set; } = string.Empty;

    public bool IsActive { get; private set; }

    public bool AutoCurrencyExchange { get; private set; }

    public EncumbranceRule EncumbranceRule { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }

    public DateTimeOffset UpdatedAt { get; private set; }

    public IReadOnlyCollection<CampaignMember> Members => _members;

    public IReadOnlyCollection<DmNote> DmNotes => _dmNotes;

    public static Campaign Create(
        Guid dungeonMasterUserId,
        string name,
        string? description,
        string? setting,
        string inviteCode,
        DateTimeOffset createdAt)
    {
        if (dungeonMasterUserId == Guid.Empty)
        {
            throw new DomainException("Campaign Dungeon Master user ID must not be empty.");
        }

        var id = Guid.CreateVersion7();
        var campaign = new Campaign
        {
            Id = id,
            DungeonMasterUserId = dungeonMasterUserId,
            Name = ValidateRequiredText(name, "Campaign name", NameMaxLength),
            Description = ValidateOptionalText(description, "Campaign description", DescriptionMaxLength),
            Setting = ValidateOptionalText(setting, "Campaign setting", SettingMaxLength),
            InviteCode = ValidateRequiredText(inviteCode, "Invite code", InviteCodeMaxLength),
            IsActive = true,
            AutoCurrencyExchange = false,
            EncumbranceRule = EncumbranceRule.None,
            CreatedAt = createdAt,
            UpdatedAt = createdAt,
        };

        campaign._members.Add(CampaignMember.Create(id, dungeonMasterUserId, CampaignMemberRole.DungeonMaster, createdAt));
        return campaign;
    }

    public void UpdateDetails(string name, string? description, bool isActive, DateTimeOffset updatedAt, string? setting = null)
    {
        Name = ValidateRequiredText(name, "Campaign name", NameMaxLength);
        Description = ValidateOptionalText(description, "Campaign description", DescriptionMaxLength);
        if (setting is not null)
        {
            Setting = ValidateOptionalText(setting, "Campaign setting", SettingMaxLength);
        }

        IsActive = isActive;
        UpdatedAt = updatedAt;
    }

    public void RegenerateInviteCode(string newInviteCode, DateTimeOffset updatedAt)
    {
        InviteCode = ValidateRequiredText(newInviteCode, "Invite code", InviteCodeMaxLength);
        UpdatedAt = updatedAt;
    }

    public void UpdateSettings(bool autoCurrencyExchange, EncumbranceRule encumbranceRule, DateTimeOffset updatedAt)
    {
        if (!Enum.IsDefined(encumbranceRule))
        {
            throw new DomainException($"Encumbrance rule '{encumbranceRule}' is not supported.");
        }

        AutoCurrencyExchange = autoCurrencyExchange;
        EncumbranceRule = encumbranceRule;
        UpdatedAt = updatedAt;
    }

    public CampaignMember AddMember(Guid userId, CampaignMemberRole memberRole, DateTimeOffset joinedAt, Guid? characterId = null)
    {
        if (!IsActive)
        {
            throw new DomainException("Cannot join an inactive campaign.");
        }

        if (_members.Any(member => member.UserId == userId))
        {
            throw new DomainException("User is already a member of this campaign.");
        }

        var member = CampaignMember.Create(Id, userId, memberRole, joinedAt, characterId);
        _members.Add(member);
        return member;
    }

    public CampaignMember RemoveMember(Guid userId)
    {
        if (userId == DungeonMasterUserId)
        {
            throw new DomainException("The campaign Dungeon Master cannot be removed from the campaign.");
        }

        var member = _members.FirstOrDefault(m => m.UserId == userId)
            ?? throw new DomainException("User is not a member of this campaign.");

        _members.Remove(member);
        return member;
    }

    public CampaignMember? FindMember(Guid userId) => _members.FirstOrDefault(m => m.UserId == userId);

    public bool CanDungeonMasterEditStats(Guid requestingUserId, Guid targetPlayerUserId)
    {
        if (requestingUserId != DungeonMasterUserId)
        {
            return false;
        }

        var targetMember = FindMember(targetPlayerUserId);
        return targetMember is not null && targetMember.CanDungeonMasterEditStats();
    }

    public DmNote AddDmNote(
        Guid authorUserId,
        string title,
        string? content,
        DateTimeOffset createdAt,
        Guid? relatedCharacterId = null,
        Guid? relatedUserId = null)
    {
        if (authorUserId != DungeonMasterUserId)
        {
            throw new DomainException("Only the campaign Dungeon Master can create DM notes.");
        }

        var note = DmNote.Create(Id, authorUserId, title, content, createdAt, relatedCharacterId, relatedUserId);
        _dmNotes.Add(note);
        return note;
    }

    private static string ValidateRequiredText(string? value, string field, int maxLength)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            throw new DomainException($"{field} must not be empty.");
        }

        var trimmed = value.Trim();
        if (trimmed.Length > maxLength)
        {
            throw new DomainException($"{field} must be at most {maxLength} characters long.");
        }

        return trimmed;
    }

    private static string ValidateOptionalText(string? value, string field, int maxLength)
    {
        var valueText = value ?? string.Empty;
        if (valueText.Length > maxLength)
        {
            throw new DomainException($"{field} must be at most {maxLength} characters long.");
        }

        return valueText;
    }
}
