using MasterRad.Api.Infrastructure;
using Microsoft.AspNetCore.Mvc;

namespace MasterRad.Api.Controllers;

/// <summary>Gives every controller the route /api/{sql|mongo}/{controller}.</summary>
[ApiController]
[Route("api/{" + CurrentDatabase.RouteKey + ":regex(^(sql|mongo)$)}/[controller]")]
public abstract class DatabaseControllerBase : ControllerBase;
