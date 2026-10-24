using Caroteka.Api.Infrastructure.Paging;
using Caroteka.Tests.Integration.Infrastructure;
using FluentValidation;
using Microsoft.Extensions.DependencyInjection;

namespace Caroteka.Tests.Integration.Compendium;

// A list query with its own validator replaces the generic paging validator, so every such validator
// has to Include(new PageQueryValidator()) or paging limits silently stop applying.
public class PageQueryValidatorGuardTests(CarotekaApiFactory factory) : IClassFixture<CarotekaApiFactory>
{
    public static TheoryData<Type> QueryTypes() =>
        [.. typeof(PageQuery).Assembly.GetTypes().Where(type => type.IsSubclassOf(typeof(PageQuery)) && !type.IsAbstract)];

    [Fact]
    public void Compendium_list_queries_are_discovered() => QueryTypes().Count.ShouldBeGreaterThanOrEqualTo(11);

    [Theory]
    [MemberData(nameof(QueryTypes))]
    public async Task Every_list_query_validator_enforces_paging_rules(Type queryType)
    {
        using var scope = factory.Services.CreateScope();
        var validator = (IValidator)scope.ServiceProvider.GetRequiredService(typeof(IValidator<>).MakeGenericType(queryType));
        var query = (PageQuery)Activator.CreateInstance(queryType)!;
        query.PageSize = PageQuery.MaxPageSize + 1;
        query.SortDirection = "sideways";

        var result = await validator.ValidateAsync(new ValidationContext<object>(query), TestContext.Current.CancellationToken);

        result.Errors.Select(error => error.PropertyName).ShouldBe(["PageSize", "SortDirection"], ignoreOrder: true);
    }
}
