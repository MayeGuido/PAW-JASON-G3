using Jason.API.Services;
using Jason.Models.Dtos;
using Microsoft.AspNetCore.Mvc;

namespace Jason.API.Controllers;

// Elemento sorpresa: ubicación de las fuentes para el globo 3D
[ApiController]
[Route("api/map")]
public class MapController : ControllerBase
{
    private readonly IMapService _mapService;

    public MapController(IMapService mapService)
    {
        _mapService = mapService;
    }

    // Público, igual que la lista de fuentes
    [HttpGet("sources")]
    public async Task<ActionResult<List<SourceLocationDto>>> GetSources(CancellationToken cancellationToken)
        => Ok(await _mapService.GetSourceLocationsAsync(cancellationToken));
}
