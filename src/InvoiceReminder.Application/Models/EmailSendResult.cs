namespace InvoiceReminder.Application.Models;

/// <summary>Resultado del envío de un correo.</summary>
public sealed record EmailSendResult
{
    private static readonly EmailSendResult SuccessResult = new(true, null);

    private EmailSendResult(bool succeeded, string? errorMessage)
    {
        Succeeded = succeeded;
        ErrorMessage = errorMessage;
    }

    public bool Succeeded { get; }

    /// <summary>Descripción del fallo, sin credenciales ni datos sensibles; null si tuvo éxito.</summary>
    public string? ErrorMessage { get; }

    public static EmailSendResult Success() => SuccessResult;

    public static EmailSendResult Failure(string errorMessage)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(errorMessage);
        return new EmailSendResult(false, errorMessage);
    }
}
