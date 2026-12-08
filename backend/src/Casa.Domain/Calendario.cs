namespace Casa.Domain;

/// <summary>Date contabili "di oggi": l'app è usata in Italia, quindi il giorno è quello di Europe/Rome.</summary>
public static class Calendario
{
    private static readonly TimeZoneInfo FusoItalia = TimeZoneInfo.FindSystemTimeZoneById("Europe/Rome");

    /// <summary>La data corrente in Italia (a mezzanotte e mezza ora italiana è già il giorno dopo, in UTC no).</summary>
    public static DateOnly OggiItalia(TimeProvider timeProvider) =>
        DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(timeProvider.GetUtcNow(), FusoItalia).DateTime);
}
