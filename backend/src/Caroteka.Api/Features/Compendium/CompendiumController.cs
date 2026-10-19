using Caroteka.Api.Infrastructure;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Caroteka.Api.Features.Compendium;

[AllowAnonymous]
[ApiController]
public abstract class CompendiumController : ControllerBase
{
    protected const string Prefix = ApiRoutes.Prefix + "/";
}
