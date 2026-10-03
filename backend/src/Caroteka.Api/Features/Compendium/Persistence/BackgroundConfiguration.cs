using Caroteka.Domain.Compendium;

namespace Caroteka.Api.Features.Compendium.Persistence;

internal sealed class BackgroundConfiguration : CompendiumEntryConfiguration<Background>
{
    protected override string TableName => "backgrounds";
}
