using Microsoft.AspNetCore.Mvc;

namespace Shameless.Api.Models.Requests.Clips;

/// <summary>Une vidéo importée depuis le site : <c>fichier</c>, et <c>filmeLe</c>, la date du fichier (ISO 8601, facultative).</summary>
public sealed class ImportDeClipRequest
{
    [FromForm(Name = "fichier")]
    public IFormFile? Fichier { get; set; }
    [FromForm(Name = "filmeLe")]
    public DateTimeOffset? FilmeLe { get; set; }
}
