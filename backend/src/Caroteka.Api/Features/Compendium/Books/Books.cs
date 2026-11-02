using System.ComponentModel;
using System.Linq.Expressions;
using Caroteka.Api.Infrastructure.Paging;
using Caroteka.Domain.Compendium;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Caroteka.Api.Features.Compendium.Books;

public sealed record BookDto : CompendiumEntryDto
{
    public required string Code { get; init; }

    public string? BookGroup { get; init; }

    public DateOnly? Published { get; init; }

    public string? Author { get; init; }

    internal static readonly Expression<Func<Book, BookDto>> Projection = book => new BookDto
    {
        Id = book.Id,
        Key = book.Key,
        Language = book.Language,
        Name = book.Name,
        OriginalName = book.OriginalName,
        Source = book.Source,
        Page = book.Page,
        DataJson = book.DataJson,
        Code = book.Code,
        BookGroup = book.BookGroup,
        Published = book.Published,
        Author = book.Author,
    };
}

public sealed class BookQuery : CompendiumQuery
{
    [Description("Book group, e.g. core or supplement.")]
    public string? Group { get; set; }
}

public sealed class BookQueryValidator : CompendiumQueryValidator<BookQuery>
{
    public BookQueryValidator()
        : base("published") =>
        FilterToken(query => query.Group);
}

public sealed class BookQueries(CompendiumReader reader)
{
    public Task<PagedResult<BookDto>> ListAsync(BookQuery query, CancellationToken cancellationToken)
    {
        var books = CompendiumReader.ApplyCommonFilters(reader.Localized<Book>(query.Language), query);

        if (!string.IsNullOrWhiteSpace(query.Group))
        {
            var group = CompendiumReader.EscapeLike(query.Group.Trim());
            books = books.Where(book => EF.Functions.ILike(book.BookGroup!, group, @"\"));
        }

        var order = query.ResolvedSortOrder;
        var sorted = string.Equals(query.SortBy, "published", StringComparison.OrdinalIgnoreCase)
            ? CompendiumReader.ThenByName(CompendiumReader.ThenBy(books.OrderBy(book => book.Published == null), book => book.Published, order), order)
            : CompendiumReader.SortByNameOrSource(books, query);

        return CompendiumReader.PageAsync(sorted, query, BookDto.Projection, cancellationToken);
    }

    public Task<BookDto> GetAsync(Guid id, CancellationToken cancellationToken) =>
        reader.GetAsync(id, BookDto.Projection, "Book", cancellationToken);
}

[Route(Prefix + "books")]
[Tags("Books")]
public sealed class BooksController(BookQueries queries) : CompendiumController
{
    [ProducesResponseType<PagedResult<BookDto>>(StatusCodes.Status200OK, "application/json")]
    [ProducesResponseType<HttpValidationProblemDetails>(StatusCodes.Status422UnprocessableEntity, "application/problem+json")]
    [HttpGet(Name = "getBooks")]
    [EndpointSummary("List source books")]
    public Task<PagedResult<BookDto>> List([FromQuery] BookQuery query, CancellationToken cancellationToken) =>
        queries.ListAsync(query, cancellationToken);

    [HttpGet("{id:guid}", Name = "getBookById")]
    [EndpointSummary("Book detail")]
    [ProducesResponseType<BookDto>(StatusCodes.Status200OK, "application/json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, "application/problem+json")]
    public Task<BookDto> Get(Guid id, CancellationToken cancellationToken) => queries.GetAsync(id, cancellationToken);
}
