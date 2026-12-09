using Jason.Models.Dtos;
using Jason.Web.Services;
using Microsoft.AspNetCore.Mvc;

namespace Jason.Web.Controllers;

// El JavaScript de la pantalla le pide aquí las traducciones y la Web se las pide a la API
public class TranslateController : Controller
{
    private readonly IJasonApiClient _api;
    private readonly ILogger<TranslateController> _logger;

    public TranslateController(IJasonApiClient api, ILogger<TranslateController> logger)
    {
        _api = api;
        _logger = logger;
    }

    [HttpPost]
    public async Task<IActionResult> Index([FromBody] TranslateRequestDto dto)
    {
        if (!ModelState.IsValid)
            return BadRequest(new { message = "No hay textos para traducir." });

        try
        {
            return Json(await _api.TranslateAsync(dto));
        }
        catch (ApiClientException exception)
        {
            return StatusCode(StatusCodes.Status503ServiceUnavailable, new { message = exception.Message });
        }
        catch (Exception exception) when (exception is HttpRequestException or TaskCanceledException)
        {
            _logger.LogError(exception, "No se pudo pedir la traducción a la API");
            return StatusCode(StatusCodes.Status503ServiceUnavailable, new { message = "No se pudo conectar con la API." });
        }
    }
}
