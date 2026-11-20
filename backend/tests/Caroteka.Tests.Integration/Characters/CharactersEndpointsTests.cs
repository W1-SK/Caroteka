using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Caroteka.Api.Features.Characters;
using Caroteka.Api.Features.Identity;
using Caroteka.Api.Infrastructure.Persistence;
using Caroteka.Domain.Campaigns;
using Caroteka.Domain.Compendium;
using Caroteka.Tests.Integration.Database;
using Caroteka.Tests.Integration.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Caroteka.Tests.Integration.Characters;

public class CharactersEndpointsTests(PostgresFixture database) : DatabaseTest(database)
{
    private readonly CancellationToken _cancellationToken = TestContext.Current.CancellationToken;

    [Fact]
    public async Task Create_list_and_get_character_respects_anonymous_public_and_idor_rules()
    {
        using var factory = Database.CreateFactory();
        using var ownerClient = CreateHttpsClient(factory);
        using var otherClient = CreateHttpsClient(factory);
        using var anonClient = CreateHttpsClient(factory);

        var (ownerJwt, ownerId) = await RegisterAsync(ownerClient, "elara@caroteka.test", "Elara_1");
        var (otherJwt, _) = await RegisterAsync(otherClient, "thief@caroteka.test", "Thief_1");
        ownerClient.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", ownerJwt);
        otherClient.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", otherJwt);

        using var invalidCreate = await ownerClient.PostAsJsonAsync("/api/v1/characters", new
        {
            name = "",
            className = "Wizard",
            raceName = "Elf",
            abilityScores = new { strength = 8, dexterity = 14, constitution = 14, intelligence = 16, wisdom = 12, charisma = 10 },
            maxHitPoints = 8,
        }, _cancellationToken);
        invalidCreate.StatusCode.ShouldBe(HttpStatusCode.UnprocessableEntity);

        using var created = await ownerClient.PostAsJsonAsync("/api/v1/characters", new
        {
            name = "Elara",
            className = "Wizard",
            subclass = "Evocation",
            raceName = "Elf",
            subraceName = "High Elf",
            background = "Sage",
            alignment = "Neutral Good",
            abilityScores = new { strength = 8, dexterity = 14, constitution = 14, intelligence = 16, wisdom = 12, charisma = 10 },
            maxHitPoints = 8,
        }, _cancellationToken);
        created.StatusCode.ShouldBe(HttpStatusCode.Created);

        var detail = await created.Content.ReadFromJsonAsync<CharacterDetailDto>(_cancellationToken);
        detail.ShouldNotBeNull();
        detail.OwnerUserId.ShouldBe(ownerId);
        detail.Level.ShouldBe(1);
        detail.ProficiencyBonus.ShouldBe(2);
        detail.Initiative.ShouldBe(2);
        detail.HitDiceUsed.ShouldBe(0);
        detail.SheetData.SavingThrows.Select(st => st.Ability)
            .ShouldBe(["Strength", "Dexterity", "Constitution", "Intelligence", "Wisdom", "Charisma"]);
        detail.SheetData.SavingThrows.Where(st => st.IsProficient).Select(st => st.Ability)
            .ShouldBe(["Intelligence", "Wisdom"], ignoreOrder: true);
        detail.SheetData.Resources.ShouldBeEmpty();
        detail.SheetData.Attacks.ShouldBeEmpty();
        detail.SheetData.Proficiencies.Armor.ShouldBeEmpty();

        using var anonPrivate = await anonClient.GetAsync($"/api/v1/characters/{detail.Id}", _cancellationToken);
        anonPrivate.StatusCode.ShouldBe(HttpStatusCode.NotFound);

        using var otherPrivate = await otherClient.GetAsync($"/api/v1/characters/{detail.Id}", _cancellationToken);
        otherPrivate.StatusCode.ShouldBe(HttpStatusCode.NotFound);

        using var otherList = await otherClient.GetAsync("/api/v1/characters", _cancellationToken);
        otherList.StatusCode.ShouldBe(HttpStatusCode.OK);
        var otherListDoc = await JsonDocument.ParseAsync(await otherList.Content.ReadAsStreamAsync(_cancellationToken), cancellationToken: _cancellationToken);
        otherListDoc.RootElement.GetProperty("totalCount").GetInt32().ShouldBe(0);

        using var makePublic = await ownerClient.PutAsJsonAsync($"/api/v1/characters/{detail.Id}", new
        {
            name = "Elara the Wise",
            background = "Sage",
            alignment = "Neutral Good",
            isPublic = true,
            sheetData = new { },
            inventory = new { },
            spellbook = new { },
        }, _cancellationToken);
        makePublic.StatusCode.ShouldBe(HttpStatusCode.OK);

        using var anonPublic = await anonClient.GetAsync($"/api/v1/characters/{detail.Id}", _cancellationToken);
        anonPublic.StatusCode.ShouldBe(HttpStatusCode.OK);
        var anonDto = await anonPublic.Content.ReadFromJsonAsync<CharacterDetailDto>(_cancellationToken);
        anonDto!.Name.ShouldBe("Elara the Wise");
    }

    [Fact]
    public async Task Level_up_and_mechanics_enforce_owner_and_rules()
    {
        using var factory = Database.CreateFactory();
        using var ownerClient = CreateHttpsClient(factory);
        using var otherClient = CreateHttpsClient(factory);

        var (ownerJwt, _) = await RegisterAsync(ownerClient, "borin@caroteka.test", "Borin_1");
        var (otherJwt, _) = await RegisterAsync(otherClient, "stranger@caroteka.test", "Stranger_1");
        ownerClient.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", ownerJwt);
        otherClient.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", otherJwt);

        var id = await CreateBasicCharacterAsync(ownerClient, "Borin");

        for (var i = 0; i < 4; i++)
        {
            using var levelUp = await ownerClient.PostAsJsonAsync($"/api/v1/characters/{id}/level-up", new { additionalHitPoints = 7 }, _cancellationToken);
            levelUp.StatusCode.ShouldBe(HttpStatusCode.OK);
        }

        using var mechanics = await ownerClient.PatchAsJsonAsync($"/api/v1/characters/{id}/mechanics", new
        {
            experiencePoints = 6500,
            armorClass = 18,
            initiative = 1,
            speed = 25,
            hitDice = "5d10",
        }, _cancellationToken);
        mechanics.StatusCode.ShouldBe(HttpStatusCode.OK);

        var updated = await mechanics.Content.ReadFromJsonAsync<CharacterDetailDto>(_cancellationToken);
        updated!.Level.ShouldBe(5);
        updated.ProficiencyBonus.ShouldBe(3);
        updated.MaxHitPoints.ShouldBe(38);
        updated.ArmorClass.ShouldBe(18);
        updated.HitDice.ShouldBe("5d10");

        using var foreignMechanics = await otherClient.PutAsJsonAsync($"/api/v1/characters/{id}/mechanics", new
        {
            experiencePoints = 0,
            armorClass = 10,
            initiative = 0,
            speed = 30,
            hitDice = "1d8",
        }, _cancellationToken);
        foreignMechanics.StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task Ability_scores_endpoint_is_owner_only_and_validates_range()
    {
        using var factory = Database.CreateFactory();
        using var ownerClient = CreateHttpsClient(factory);
        using var otherClient = CreateHttpsClient(factory);

        var (ownerJwt, _) = await RegisterAsync(ownerClient, "scores@caroteka.test", "Scores_1");
        var (otherJwt, _) = await RegisterAsync(otherClient, "scores-thief@caroteka.test", "ScoresThief_1");
        ownerClient.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", ownerJwt);
        otherClient.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", otherJwt);

        var id = await CreateBasicCharacterAsync(ownerClient, "Scores");
        var scores = new { strength = 16, dexterity = 12, constitution = 16, intelligence = 10, wisdom = 14, charisma = 8 };

        using var updated = await ownerClient.PutAsJsonAsync($"/api/v1/characters/{id}/ability-scores", scores, _cancellationToken);
        updated.StatusCode.ShouldBe(HttpStatusCode.OK);
        var dto = await updated.Content.ReadFromJsonAsync<CharacterDetailDto>(_cancellationToken);
        dto!.AbilityScores.Strength.ShouldBe(16);
        dto.AbilityScores.Wisdom.ShouldBe(14);
        dto.AbilityScores.Charisma.ShouldBe(8);

        using var tooHigh = await ownerClient.PutAsJsonAsync($"/api/v1/characters/{id}/ability-scores",
            scores with { strength = 31 }, _cancellationToken);
        tooHigh.StatusCode.ShouldBe(HttpStatusCode.UnprocessableEntity);
        var problem = await JsonDocument.ParseAsync(await tooHigh.Content.ReadAsStreamAsync(_cancellationToken), cancellationToken: _cancellationToken);
        problem.RootElement.GetProperty("errors").TryGetProperty("strength", out _).ShouldBeTrue();

        using var missing = await ownerClient.PutAsJsonAsync($"/api/v1/characters/{id}/ability-scores",
            new { strength = 10 }, _cancellationToken);
        missing.StatusCode.ShouldBe(HttpStatusCode.UnprocessableEntity);

        using var foreign = await otherClient.PutAsJsonAsync($"/api/v1/characters/{id}/ability-scores", scores, _cancellationToken);
        foreign.StatusCode.ShouldBe(HttpStatusCode.NotFound);

        using var unknown = await ownerClient.PutAsJsonAsync($"/api/v1/characters/{Guid.CreateVersion7()}/ability-scores", scores, _cancellationToken);
        unknown.StatusCode.ShouldBe(HttpStatusCode.NotFound);

        using var reread = await ownerClient.GetAsync($"/api/v1/characters/{id}", _cancellationToken);
        var stored = await reread.Content.ReadFromJsonAsync<CharacterDetailDto>(_cancellationToken);
        stored!.AbilityScores.Strength.ShouldBe(16);
        stored.AbilityScores.Constitution.ShouldBe(16);
    }

    [Fact]
    public async Task Mechanics_hit_dice_used_is_optional_and_bounded_by_level()
    {
        using var factory = Database.CreateFactory();
        using var ownerClient = CreateHttpsClient(factory);
        var (ownerJwt, _) = await RegisterAsync(ownerClient, "hitdice@caroteka.test", "HitDice_1");
        ownerClient.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", ownerJwt);

        var id = await CreateBasicCharacterAsync(ownerClient, "Dicey");
        using (var levelUp = await ownerClient.PostAsJsonAsync($"/api/v1/characters/{id}/level-up", new { additionalHitPoints = 6 }, _cancellationToken))
        {
            levelUp.StatusCode.ShouldBe(HttpStatusCode.OK);
        }

        using var set = await ownerClient.PutAsJsonAsync($"/api/v1/characters/{id}/mechanics", new
        {
            experiencePoints = 300,
            armorClass = 16,
            initiative = 1,
            speed = 30,
            hitDice = "2d10",
            hitDiceUsed = 2,
        }, _cancellationToken);
        set.StatusCode.ShouldBe(HttpStatusCode.OK);
        (await set.Content.ReadFromJsonAsync<CharacterDetailDto>(_cancellationToken))!.HitDiceUsed.ShouldBe(2);

        using var omitted = await ownerClient.PatchAsJsonAsync($"/api/v1/characters/{id}/mechanics", new
        {
            experiencePoints = 350,
            armorClass = 16,
            initiative = 1,
            speed = 30,
            hitDice = "2d10",
        }, _cancellationToken);
        omitted.StatusCode.ShouldBe(HttpStatusCode.OK);
        var kept = await omitted.Content.ReadFromJsonAsync<CharacterDetailDto>(_cancellationToken);
        kept!.HitDiceUsed.ShouldBe(2);
        kept.ExperiencePoints.ShouldBe(350);

        using var aboveLevel = await ownerClient.PatchAsJsonAsync($"/api/v1/characters/{id}/mechanics", new
        {
            experiencePoints = 400,
            armorClass = 16,
            initiative = 1,
            speed = 30,
            hitDice = "2d10",
            hitDiceUsed = 3,
        }, _cancellationToken);
        aboveLevel.StatusCode.ShouldBe(HttpStatusCode.UnprocessableEntity);

        using var negative = await ownerClient.PatchAsJsonAsync($"/api/v1/characters/{id}/mechanics", new
        {
            experiencePoints = 400,
            armorClass = 16,
            initiative = 1,
            speed = 30,
            hitDice = "2d10",
            hitDiceUsed = -1,
        }, _cancellationToken);
        negative.StatusCode.ShouldBe(HttpStatusCode.UnprocessableEntity);

        using var reread = await ownerClient.GetAsync($"/api/v1/characters/{id}", _cancellationToken);
        var stored = await reread.Content.ReadFromJsonAsync<CharacterDetailDto>(_cancellationToken);
        stored!.HitDiceUsed.ShouldBe(2);
        stored.ExperiencePoints.ShouldBe(350);
    }

    [Fact]
    public async Task Profile_update_round_trips_extended_sheet_data_and_rejects_invalid_resources()
    {
        using var factory = Database.CreateFactory();
        using var ownerClient = CreateHttpsClient(factory);
        var (ownerJwt, _) = await RegisterAsync(ownerClient, "sheet@caroteka.test", "Sheet_1");
        ownerClient.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", ownerJwt);

        var id = await CreateBasicCharacterAsync(ownerClient, "Thorin");
        var sheetData = new
        {
            resources = new Dictionary<string, object>
            {
                ["SecondWind"] = new { current = 1, max = 1, resetOn = "ShortRest" },
                ["Arrows"] = new { current = 20, max = (int?)null, resetOn = (string?)null },
            },
            inspiration = true,
            proficiencies = new { armor = new[] { "All armor", "Shields" }, weapons = new[] { "Martial weapons" }, tools = new[] { "Smith's tools" } },
            resistances = new[] { "poison" },
            immunities = Array.Empty<string>(),
            senses = new[] { "Darkvision 60 ft" },
            attacks = new[]
            {
                new { name = "Battleaxe", attackBonus = 5, damage = "1d8+3", damageType = "slashing", range = "5 ft", notes = (string?)"Versatile 1d10+3" },
            },
            personalityTraits = "Never retreats.",
            appearance = "Red braided beard.",
            backstory = "Born under the mountain.",
            notes = "Owes 20 gp to the innkeeper.",
        };

        using var updated = await ownerClient.PutAsJsonAsync($"/api/v1/characters/{id}", new
        {
            name = "Thorin",
            background = "Soldier",
            alignment = "Lawful Good",
            isPublic = false,
            sheetData,
            inventory = new { },
            spellbook = new { },
        }, _cancellationToken);
        updated.StatusCode.ShouldBe(HttpStatusCode.OK);

        using var reread = await ownerClient.GetAsync($"/api/v1/characters/{id}", _cancellationToken);
        var json = await JsonDocument.ParseAsync(await reread.Content.ReadAsStreamAsync(_cancellationToken), cancellationToken: _cancellationToken);
        var sheet = json.RootElement.GetProperty("sheetData");

        var secondWind = sheet.GetProperty("resources").GetProperty("SecondWind");
        secondWind.GetProperty("current").GetInt32().ShouldBe(1);
        secondWind.GetProperty("max").GetInt32().ShouldBe(1);
        secondWind.GetProperty("resetOn").GetString().ShouldBe("ShortRest");
        var arrows = sheet.GetProperty("resources").GetProperty("Arrows");
        arrows.GetProperty("current").GetInt32().ShouldBe(20);
        arrows.GetProperty("max").ValueKind.ShouldBe(JsonValueKind.Null);
        arrows.GetProperty("resetOn").ValueKind.ShouldBe(JsonValueKind.Null);

        sheet.GetProperty("inspiration").GetBoolean().ShouldBeTrue();
        sheet.GetProperty("proficiencies").GetProperty("armor").EnumerateArray().Select(e => e.GetString()).ShouldBe(["All armor", "Shields"]);
        sheet.GetProperty("proficiencies").GetProperty("tools")[0].GetString().ShouldBe("Smith's tools");
        sheet.GetProperty("resistances")[0].GetString().ShouldBe("poison");
        sheet.GetProperty("immunities").GetArrayLength().ShouldBe(0);
        sheet.GetProperty("senses")[0].GetString().ShouldBe("Darkvision 60 ft");
        var attack = sheet.GetProperty("attacks")[0];
        attack.GetProperty("name").GetString().ShouldBe("Battleaxe");
        attack.GetProperty("attackBonus").GetInt32().ShouldBe(5);
        attack.GetProperty("damage").GetString().ShouldBe("1d8+3");
        attack.GetProperty("damageType").GetString().ShouldBe("slashing");
        attack.GetProperty("range").GetString().ShouldBe("5 ft");
        attack.GetProperty("notes").GetString().ShouldBe("Versatile 1d10+3");
        sheet.GetProperty("appearance").GetString().ShouldBe("Red braided beard.");
        sheet.GetProperty("backstory").GetString().ShouldBe("Born under the mountain.");
        sheet.GetProperty("notes").GetString().ShouldBe("Owes 20 gp to the innkeeper.");

        using var invalid = await ownerClient.PutAsJsonAsync($"/api/v1/characters/{id}", new
        {
            name = "Thorin",
            sheetData = new
            {
                resources = new Dictionary<string, object>
                {
                    ["Rage"] = new { current = 3, max = 2, resetOn = "Dawn" },
                },
                attacks = (object?)null,
            },
            inventory = new { },
            spellbook = new { },
        }, _cancellationToken);
        invalid.StatusCode.ShouldBe(HttpStatusCode.UnprocessableEntity);
        var problem = await JsonDocument.ParseAsync(await invalid.Content.ReadAsStreamAsync(_cancellationToken), cancellationToken: _cancellationToken);
        var errors = problem.RootElement.GetProperty("errors");
        errors.TryGetProperty("sheetData.resources[Rage].max", out _).ShouldBeTrue();
        errors.TryGetProperty("sheetData.resources[Rage].resetOn", out _).ShouldBeTrue();
        errors.TryGetProperty("sheetData.attacks", out _).ShouldBeTrue();

        using var integerResources = await ownerClient.PutAsJsonAsync($"/api/v1/characters/{id}", new
        {
            name = "Thorin",
            sheetData = new { resources = new Dictionary<string, int> { ["Rage"] = 2 } },
            inventory = new { },
            spellbook = new { },
        }, _cancellationToken);
        integerResources.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task Stored_sheet_data_without_new_fields_is_still_readable()
    {
        using var factory = Database.CreateFactory();
        using var ownerClient = CreateHttpsClient(factory);
        var (ownerJwt, _) = await RegisterAsync(ownerClient, "oldsheet@caroteka.test", "OldSheet_1");
        ownerClient.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", ownerJwt);

        var id = await CreateBasicCharacterAsync(ownerClient, "Veteran");

        await using (var scope = factory.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            await db.Database.ExecuteSqlAsync(
                $$$"""
                UPDATE characters SET sheet_data = '{"skills":[],"savingThrows":[],"languages":["Common"],"featuresAndTraits":[],"conditions":[],"resources":[{"name":"Rage","currentUses":2,"maxUses":2,"recoveryType":"LongRest"}],"passivePerception":10,"personality":{"appearance":"Scarred","personalityTraits":"Brave","ideals":"","bonds":"","flaws":"","backstory":"Exiled"}}'::jsonb
                WHERE id = {{{id}}}
                """,
                _cancellationToken);
        }

        using var response = await ownerClient.GetAsync($"/api/v1/characters/{id}", _cancellationToken);
        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        var dto = await response.Content.ReadFromJsonAsync<CharacterDetailDto>(_cancellationToken);
        var sheet = dto!.SheetData;
        sheet.Resources["Rage"].ShouldBe(new CharacterResourceDto { Current = 2, Max = 2, ResetOn = "LongRest" });
        sheet.Appearance.ShouldBe("Scarred");
        sheet.Backstory.ShouldBe("Exiled");
        sheet.PersonalityTraits.ShouldBe("Brave");
        sheet.Inspiration.ShouldBeFalse();
        sheet.Proficiencies.Weapons.ShouldBeEmpty();
        sheet.Attacks.ShouldBeEmpty();
        sheet.Notes.ShouldBe(string.Empty);
    }

    [Fact]
    public async Task Inventory_and_spellbook_validate_compendium_references_against_srd_and_ownership()
    {
        using var factory = Database.CreateFactory().WithSetting("Compendium:SrdOnly", "true");
        using var ownerClient = CreateHttpsClient(factory);
        var (ownerJwt, ownerId) = await RegisterAsync(ownerClient, "mage@caroteka.test", "Mage_1");
        ownerClient.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", ownerJwt);

        var (srdItemId, fullItemId, foreignHbItemId, srdSpellId, fullSpellId, ownHbSpellId) =
            await SeedCompendiumFixturesAsync(factory, ownerId);

        var charId = await CreateBasicCharacterAsync(ownerClient, "Mage");

        using var validInventory = await ownerClient.PatchAsJsonAsync($"/api/v1/characters/{charId}/inventory", new
        {
            goldPieces = 25,
            items = new[]
            {
                new { name = "Longsword", quantity = 1, weightPerUnit = 3m, isEquipped = true, compendiumItemId = (Guid?)srdItemId },
            },
        }, _cancellationToken);
        validInventory.StatusCode.ShouldBe(HttpStatusCode.OK);

        using var fullItemBlocked = await ownerClient.PatchAsJsonAsync($"/api/v1/characters/{charId}/inventory", new
        {
            items = new[]
            {
                new { name = "Non-SRD", quantity = 1, weightPerUnit = 1m, compendiumItemId = (Guid?)fullItemId },
            },
        }, _cancellationToken);
        fullItemBlocked.StatusCode.ShouldBe(HttpStatusCode.UnprocessableEntity);

        using var foreignHbBlocked = await ownerClient.PatchAsJsonAsync($"/api/v1/characters/{charId}/inventory", new
        {
            items = new[]
            {
                new { name = "Private Item", quantity = 1, weightPerUnit = 1m, compendiumItemId = (Guid?)foreignHbItemId },
            },
        }, _cancellationToken);
        foreignHbBlocked.StatusCode.ShouldBe(HttpStatusCode.UnprocessableEntity);

        using var unknownItemBlocked = await ownerClient.PatchAsJsonAsync($"/api/v1/characters/{charId}/inventory", new
        {
            items = new[]
            {
                new { name = "Ghost", quantity = 1, weightPerUnit = 1m, compendiumItemId = (Guid?)Guid.CreateVersion7() },
            },
        }, _cancellationToken);
        unknownItemBlocked.StatusCode.ShouldBe(HttpStatusCode.UnprocessableEntity);

        using var nullInventoryItems = await ownerClient.PatchAsJsonAsync($"/api/v1/characters/{charId}/inventory", new
        {
            items = (object?)null,
        }, _cancellationToken);
        nullInventoryItems.StatusCode.ShouldBe(HttpStatusCode.UnprocessableEntity);

        using var validSpells = await ownerClient.PatchAsJsonAsync($"/api/v1/characters/{charId}/spells", new
        {
            spellcastingAbility = "Intelligence",
            spells = new object[]
            {
                new { name = "Magic Missile", level = 1, isPrepared = true, school = "Evocation", compendiumSpellId = (Guid?)srdSpellId },
            },
            spellSlots = new[] { new { level = 1, total = 2, used = 0 } },
        }, _cancellationToken);
        validSpells.StatusCode.ShouldBe(HttpStatusCode.OK);

        using var fullSpellBlocked = await ownerClient.PatchAsJsonAsync($"/api/v1/characters/{charId}/spells", new
        {
            spells = new object[]
            {
                new { name = "Full Only", level = 2, isPrepared = true, school = "Evocation", compendiumSpellId = (Guid?)fullSpellId },
            },
        }, _cancellationToken);
        fullSpellBlocked.StatusCode.ShouldBe(HttpStatusCode.UnprocessableEntity);

        // The SRD lock governs official content only; a user's own homebrew stays referenceable.
        using var ownHbAllowedUnderSrd = await ownerClient.PatchAsJsonAsync($"/api/v1/characters/{charId}/spells", new
        {
            spells = new object[]
            {
                new { name = "Mage Spark", level = 1, isPrepared = true, school = "Evocation", compendiumSpellId = (Guid?)ownHbSpellId },
            },
        }, _cancellationToken);
        ownHbAllowedUnderSrd.StatusCode.ShouldBe(HttpStatusCode.OK);
    }

    [Fact]
    public async Task Compendium_visibility_allows_own_homebrew_when_srd_lock_is_disabled()
    {
        using var factory = Database.CreateFactory().WithSetting("Compendium:SrdOnly", "false");
        using var ownerClient = CreateHttpsClient(factory);
        var (ownerJwt, ownerId) = await RegisterAsync(ownerClient, "hb-mage@caroteka.test", "HbMage_1");
        ownerClient.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", ownerJwt);

        var (_, _, foreignHbItemId, _, _, ownHbSpellId) = await SeedCompendiumFixturesAsync(factory, ownerId);
        var charId = await CreateBasicCharacterAsync(ownerClient, "HbMage");

        using var ownHbAllowed = await ownerClient.PatchAsJsonAsync($"/api/v1/characters/{charId}/spells", new
        {
            spells = new object[]
            {
                new { name = "Mage Spark", level = 1, isPrepared = true, school = "Evocation", compendiumSpellId = (Guid?)ownHbSpellId },
            },
        }, _cancellationToken);
        ownHbAllowed.StatusCode.ShouldBe(HttpStatusCode.OK);

        using var foreignHbStillBlocked = await ownerClient.PatchAsJsonAsync($"/api/v1/characters/{charId}/inventory", new
        {
            items = new[]
            {
                new { name = "Foreign HB", quantity = 1, weightPerUnit = 1m, compendiumItemId = (Guid?)foreignHbItemId },
            },
        }, _cancellationToken);
        foreignHbStillBlocked.StatusCode.ShouldBe(HttpStatusCode.UnprocessableEntity);
    }

    [Fact]
    public async Task Hit_points_patch_allows_campaign_dm_only_when_player_enabled_consent()
    {
        using var factory = Database.CreateFactory();
        using var dmClient = CreateHttpsClient(factory);
        using var playerClient = CreateHttpsClient(factory);

        var (dmJwt, dmId) = await RegisterAsync(dmClient, "dm-hp@caroteka.test", "DmHp_1");
        var (playerJwt, playerId) = await RegisterAsync(playerClient, "player-hp@caroteka.test", "PlayerHp_1");
        dmClient.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", dmJwt);
        playerClient.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", playerJwt);

        var charId = await CreateBasicCharacterAsync(playerClient, "Cleric");
        var campaignId = await SeedCampaignWithPlayerAsync(factory, dmId, playerId, charId);

        using var dmBeforeConsent = await dmClient.PatchAsJsonAsync($"/api/v1/characters/{charId}/hit-points", new
        {
            currentHitPoints = 5,
            temporaryHitPoints = 0,
        }, _cancellationToken);
        dmBeforeConsent.StatusCode.ShouldBe(HttpStatusCode.NotFound);

        await GrantDmConsentAsync(factory, campaignId, playerId);

        using var dmAfterConsent = await dmClient.PatchAsJsonAsync($"/api/v1/characters/{charId}/hit-points", new
        {
            currentHitPoints = 0,
            temporaryHitPoints = 2,
            deathSaves = new { successes = 1, failures = 1 },
        }, _cancellationToken);
        dmAfterConsent.StatusCode.ShouldBe(HttpStatusCode.OK);

        var dto = await dmAfterConsent.Content.ReadFromJsonAsync<CharacterDetailDto>(_cancellationToken);
        dto!.CurrentHitPoints.ShouldBe(0);
        dto.TemporaryHitPoints.ShouldBe(2);
        dto.DeathSaves.Successes.ShouldBe(1);
        dto.DeathSaves.Failures.ShouldBe(1);
    }

    [Fact]
    public async Task Delete_character_removes_only_owners_character()
    {
        using var factory = Database.CreateFactory();
        using var ownerClient = CreateHttpsClient(factory);
        using var otherClient = CreateHttpsClient(factory);

        var (ownerJwt, _) = await RegisterAsync(ownerClient, "del-own@caroteka.test", "DelOwn_1");
        var (otherJwt, _) = await RegisterAsync(otherClient, "del-oth@caroteka.test", "DelOth_1");
        ownerClient.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", ownerJwt);
        otherClient.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", otherJwt);

        var id = await CreateBasicCharacterAsync(ownerClient, "Doomed");

        using var foreignDelete = await otherClient.DeleteAsync($"/api/v1/characters/{id}", _cancellationToken);
        foreignDelete.StatusCode.ShouldBe(HttpStatusCode.NotFound);

        using var ownDelete = await ownerClient.DeleteAsync($"/api/v1/characters/{id}", _cancellationToken);
        ownDelete.StatusCode.ShouldBe(HttpStatusCode.NoContent);

        using var getAfter = await ownerClient.GetAsync($"/api/v1/characters/{id}", _cancellationToken);
        getAfter.StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }

    private static HttpClient CreateHttpsClient(CarotekaApiFactory factory) =>
        factory.CreateClient(new Microsoft.AspNetCore.Mvc.Testing.WebApplicationFactoryClientOptions
        {
            BaseAddress = new Uri("https://localhost"),
            HandleCookies = false,
        });

    private async Task<(string Jwt, Guid UserId)> RegisterAsync(HttpClient client, string email, string userName)
    {
        using var response = await client.PostAsJsonAsync("/api/v1/auth/register", new
        {
            email,
            userName,
            password = "CorrectHorseBattery99!",
            passwordConfirmation = "CorrectHorseBattery99!",
        }, _cancellationToken);
        response.StatusCode.ShouldBe(HttpStatusCode.Created);
        var auth = await response.Content.ReadFromJsonAsync<AuthResponse>(_cancellationToken);
        return (auth!.AccessToken, auth.UserId);
    }

    private async Task<Guid> CreateBasicCharacterAsync(HttpClient client, string name)
    {
        using var response = await client.PostAsJsonAsync("/api/v1/characters", new
        {
            name,
            className = "Fighter",
            raceName = "Human",
            abilityScores = new { strength = 14, dexterity = 12, constitution = 14, intelligence = 10, wisdom = 10, charisma = 10 },
            maxHitPoints = 10,
        }, _cancellationToken);
        response.StatusCode.ShouldBe(HttpStatusCode.Created);
        var dto = await response.Content.ReadFromJsonAsync<CharacterDetailDto>(_cancellationToken);
        return dto!.Id;
    }

    private async Task<(Guid SrdItemId, Guid FullItemId, Guid ForeignHbItemId, Guid SrdSpellId, Guid FullSpellId, Guid OwnHbSpellId)>
        SeedCompendiumFixturesAsync(CarotekaApiFactory factory, Guid ownerId)
    {
        var foreignUser = Caroteka.Domain.Identity.User.Create("hbother@caroteka.test", "HbOther", "hash", DateTimeOffset.UtcNow);

        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        db.Users.Add(foreignUser);

        var srdItem = new Item(
            new CompendiumEntryHeader("longsword|phb", "en", "Longsword", null, "PHB", 149, ContentOrigin.Srd, true, null, "{}"),
            "Melee Weapon", "martial weapon", "None", "none", false, weight: 3m, valueInCopper: 1500);
        var fullItem = new Item(
            new CompendiumEntryHeader("sun-blade|dmg", "en", "Sun Blade", null, "DMG", 205, ContentOrigin.Full, false, null, "{}"),
            "Weapon", "weapon", "Rare", "rare", true, weight: 3m);
        var foreignHbItem = new Item(
            new CompendiumEntryHeader(CompendiumKey.ForHomebrew("secret-blade", foreignUser.Id), "en", "Secret Blade", null, "HB", 1, ContentOrigin.Homebrew, false, foreignUser.Id, "{}"),
            "Weapon", "weapon", "Rare", "rare", false, weight: 1m);

        var srdSpell = new Spell(
            new CompendiumEntryHeader("magic-missile|phb", "en", "Magic Missile", null, "PHB", 257, ContentOrigin.Srd, true, null, "{}"),
            1, "Evocation", "evocation", "1 action", "120 feet", "V, S", "Instantaneous", false, false, classes: ["Wizard"], damageTypes: ["force"]);
        var fullSpell = new Spell(
            new CompendiumEntryHeader("tashas-brew|tce", "en", "Tasha Brew", null, "TCE", 115, ContentOrigin.Full, false, null, "{}"),
            2, "Transmutation", "transmutation", "1 action", "Self", "V, S", "1 minute", false, true, classes: ["Wizard"]);
        var ownHbSpell = new Spell(
            new CompendiumEntryHeader(CompendiumKey.ForHomebrew("mage-spark", ownerId), "en", "Mage Spark", null, "HB", 1, ContentOrigin.Homebrew, false, ownerId, "{}"),
            1, "Evocation", "evocation", "1 action", "30 feet", "V", "Instantaneous", false, false, classes: ["Wizard"], damageTypes: ["lightning"]);

        db.Items.AddRange(srdItem, fullItem, foreignHbItem);
        db.Spells.AddRange(srdSpell, fullSpell, ownHbSpell);
        await db.SaveChangesAsync(_cancellationToken);

        return (srdItem.Id, fullItem.Id, foreignHbItem.Id, srdSpell.Id, fullSpell.Id, ownHbSpell.Id);
    }

    private async Task<Guid> SeedCampaignWithPlayerAsync(CarotekaApiFactory factory, Guid dmId, Guid playerId, Guid characterId)
    {
        var now = DateTimeOffset.UtcNow;
        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();

        var campaign = Campaign.Create(dmId, "HP Test Campaign", null, null, "CARO-HP999999", now);
        campaign.AddMember(playerId, CampaignMemberRole.Player, now, characterId);
        db.Campaigns.Add(campaign);

        var character = await db.Characters.SingleAsync(c => c.Id == characterId, _cancellationToken);
        character.AssignToCampaign(campaign.Id, now);

        await db.SaveChangesAsync(_cancellationToken);
        return campaign.Id;
    }

    private async Task GrantDmConsentAsync(CarotekaApiFactory factory, Guid campaignId, Guid playerId)
    {
        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();

        var member = await db.CampaignMembers.SingleAsync(m => m.CampaignId == campaignId && m.UserId == playerId, _cancellationToken);
        member.GrantDmStatEditPermission();
        await db.SaveChangesAsync(_cancellationToken);
    }
}
