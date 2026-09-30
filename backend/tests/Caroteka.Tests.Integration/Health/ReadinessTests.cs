using System.Net;
using Caroteka.Tests.Integration.Database;

namespace Caroteka.Tests.Integration.Health;

public class ReadinessTests(PostgresFixture database) : DatabaseTest(database)
{
    [Fact]
    public async Task Ready_endpoint_is_healthy_with_live_database()
    {
        using var factory = Database.CreateFactory();
        using var client = factory.CreateClient();

        using var response = await client.GetAsync("/health/ready", TestContext.Current.CancellationToken);

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        (await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken)).ShouldBe("Healthy");
    }
}
