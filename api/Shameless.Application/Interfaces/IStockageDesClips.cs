namespace Shameless.Application.Interfaces;

/// <summary>Les vidéos des clips, dans le stockage de l'Instance (un dossier sur un volume, ADR 0014).</summary>
public interface IStockageDesClips
{
    /// <summary>Écrit la vidéo sous un nouveau nom, choisi par le stockage, et renvoie ce nom.</summary>
    Task<string> EnregistrerAsync(Stream video, string extension, CancellationToken ct);

    /// <summary>Le chemin absolu du fichier à servir, sa version de lecture (mp4) si elle existe ; null s'il n'existe pas (ou plus).</summary>
    string? Trouver(string fichier);

    /// <summary>Supprime le fichier et sa version de lecture, s'ils existent.</summary>
    void Supprimer(string fichier);
}
