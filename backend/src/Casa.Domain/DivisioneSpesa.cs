namespace Casa.Domain;

/// <summary>Come si divide un'uscita ripartita tra i membri.</summary>
public enum DivisioneSpesa : short
{
    /// <summary>Secondo i pesi predefiniti dell'abitazione.</summary>
    Quote = 1,

    /// <summary>Solo del pagatore: non genera debiti.</summary>
    Personale = 2,

    /// <summary>Importi indicati per ciascun membro.</summary>
    Personalizzata = 3,
}
