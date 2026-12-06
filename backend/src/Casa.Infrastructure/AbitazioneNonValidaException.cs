namespace Casa.Infrastructure;

/// <summary>Tentativo di salvare un dato di un'abitazione diversa da quella corrente.</summary>
public sealed class AbitazioneNonValidaException(string message) : InvalidOperationException(message);
