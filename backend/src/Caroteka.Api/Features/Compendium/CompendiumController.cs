using Caroteka.Api.Infrastructure;
using Microsoft.AspNetCore.Mvc;

namespace Caroteka.Api.Features.Compendium;

[ApiController]
public abstract class CompendiumController : ControllerBase
{
    protected const string Prefix = ApiRoutes.Prefix + "/";
}
