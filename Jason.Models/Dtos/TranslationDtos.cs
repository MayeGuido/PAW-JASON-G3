using System.ComponentModel.DataAnnotations;

namespace Jason.Models.Dtos;

// Textos que se quieren pasar a español
public class TranslateRequestDto
{
    [Required(ErrorMessage = "No hay textos para traducir.")]
    [MinLength(1, ErrorMessage = "No hay textos para traducir.")]
    [MaxLength(130, ErrorMessage = "Se pueden traducir hasta 130 textos a la vez.")]
    public List<string> Texts { get; set; } = new();
}

// Las traducciones vienen en el mismo orden en que se mandaron los textos
public class TranslateResponseDto
{
    public List<string> Texts { get; set; } = new();
}
