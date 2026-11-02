using Caroteka.Api.Infrastructure;
using Caroteka.Api.Infrastructure.OpenApi;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Caroteka.Api.Features.Compendium;

[AllowAnonymous]
[DocumentedOptionalAuthentication]
[ApiController]
public abstract class CompendiumController : ControllerBase
{
    protected const string Prefix = ApiRoutes.Prefix + "/";
}
