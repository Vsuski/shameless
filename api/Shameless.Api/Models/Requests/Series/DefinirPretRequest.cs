namespace Shameless.Api.Models.Requests.Series;

/// <summary>Le Capitaine se met « prêt » (<c>true</c>) ou se remet « pas prêt » (<c>false</c>).</summary>
public sealed record DefinirPretRequest(bool Pret);

/// <summary>Le Side choisi : "blue" | "red" ; l'organisateur, qui donne celui de l'Équipe A, peut aussi demander "pile-ou-face".</summary>
public sealed record ChoisirSideRequest(string Side);

/// <summary>Le rôle déclaré d'un joueur pour les prochaines games.</summary>
public sealed record ChoisirRoleRequest(Shameless.Application.Picker.Role Role);
