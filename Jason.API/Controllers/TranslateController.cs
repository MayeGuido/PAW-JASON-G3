using Jason.API.Services;
using Jason.Models.Dtos;
using Microsoft.AspNetCore.Mvc;

namespace Jason.API.Controllers;

// Traduce al español los textos de las fichas
[ApiController]
[Route("api/translate")]
public class TranslateController : ControllerBase
{
    private readonly ITranslationService _translationService;

    public TranslateController(ITranslationService translationService)
    {
        _translationService = translationService;
    }

    // Público: quien no sabe inglés puede leer el contenido sin crear una cuenta
    [HttpPost]
    public async Task<ActionResult<TranslateResponseDto>> Post(TranslateRequestDto dto, CancellationToken cancellationToken)
    {
        List<string> texts = await _translationService.ToSpanishAsync(dto.Texts, cancellationToken);
        return Ok(new TranslateResponseDto { Texts = texts });
    }
}
