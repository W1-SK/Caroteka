using System.ComponentModel;
using System.Linq.Expressions;
using Caroteka.Api.Infrastructure.Paging;
using Caroteka.Domain.Compendium;
using Microsoft.AspNetCore.Mvc;

namespace Caroteka.Api.Features.Compendium.Items;

public sealed record ItemDto : CompendiumEntryDto
{
    public required string ItemType { get; init; }

    public required string Rarity { get; init; }

    public required bool RequiresAttunement { get; init; }

    public string? AttunementRequirement { get; init; }

    [Description("Weight in pounds.")]
    public decimal? Weight { get; init; }

    public long? ValueInCopper { get; init; }

    public string? Damage { get; init; }

    public string? Properties { get; init; }

    internal static readonly Expression<Func<Item, ItemDto>> Projection = item => new ItemDto
    {
        Id = item.Id,
        Key = item.Key,
        Language = item.Language,
        Name = item.Name,
        OriginalName = item.OriginalName,
        Source = item.Source,
        Page = item.Page,
        DataJson = item.DataJson,
        ItemType = item.ItemType,
        Rarity = item.Rarity,
        RequiresAttunement = item.RequiresAttunement,
        AttunementRequirement = item.AttunementRequirement,
        Weight = item.Weight,
        ValueInCopper = item.ValueInCopper,
        Damage = item.Damage,
        Properties = item.PropertiesDisplay,
    };
}

public sealed class ItemQuery : CompendiumQuery
{
    [Description("Item type as a filter token, e.g. potion (see /search/filters).")]
    public string? Type { get; set; }

    [Description("Rarity as a filter token, e.g. very rare.")]
    public string? Rarity { get; set; }

    public bool? RequiresAttunement { get; set; }
}

public sealed class ItemQueryValidator : CompendiumQueryValidator<ItemQuery>
{
    public ItemQueryValidator()
        : base("type", "rarity")
    {
        FilterToken(query => query.Type);
        FilterToken(query => query.Rarity);
    }
}

public sealed class ItemQueries(CompendiumReader reader)
{
    public Task<PagedResult<ItemDto>> ListAsync(ItemQuery query, CancellationToken cancellationToken)
    {
        var items = CompendiumReader.ApplyCommonFilters(reader.Localized<Item>(query.Language), query);

        if (CompendiumReader.Token(query.Type) is { } type)
        {
            items = items.Where(item => item.ItemTypeToken == type);
        }

        if (CompendiumReader.Token(query.Rarity) is { } rarity)
        {
            items = items.Where(item => item.RarityToken == rarity);
        }

        if (query.RequiresAttunement is { } attunement)
        {
            items = items.Where(item => item.RequiresAttunement == attunement);
        }

        var order = query.ResolvedSortOrder;
        var sorted = query.SortBy?.ToLowerInvariant() switch
        {
            "type" => CompendiumReader.ThenByName(CompendiumReader.OrderBy(items, item => item.ItemType, order), order),
            "rarity" => CompendiumReader.ThenByName(CompendiumReader.OrderBy(items, item => item.Rarity, order), order),
            _ => CompendiumReader.SortByNameOrSource(items, query),
        };

        return CompendiumReader.PageAsync(sorted, query, ItemDto.Projection, cancellationToken);
    }

    public Task<ItemDto> GetAsync(Guid id, CancellationToken cancellationToken) =>
        reader.GetAsync(id, ItemDto.Projection, "Item", cancellationToken);
}

[Route(Prefix + "items")]
[Tags("Items")]
public sealed class ItemsController(ItemQueries queries) : CompendiumController
{
    [ProducesResponseType<PagedResult<ItemDto>>(StatusCodes.Status200OK, "application/json")]
    [ProducesResponseType<HttpValidationProblemDetails>(StatusCodes.Status422UnprocessableEntity, "application/problem+json")]
    [HttpGet(Name = "getItems")]
    [EndpointSummary("List and search items")]
    public Task<PagedResult<ItemDto>> List([FromQuery] ItemQuery query, CancellationToken cancellationToken) =>
        queries.ListAsync(query, cancellationToken);

    [HttpGet("{id:guid}", Name = "getItemById")]
    [EndpointSummary("Item detail")]
    [ProducesResponseType<ItemDto>(StatusCodes.Status200OK, "application/json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, "application/problem+json")]
    public Task<ItemDto> Get(Guid id, CancellationToken cancellationToken) => queries.GetAsync(id, cancellationToken);
}
