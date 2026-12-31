using System.Net;

namespace ParadiseVPN.Core.Networking;

public class CabinetApiException(string message, HttpStatusCode statusCode = 0) : Exception(message)
{
    public HttpStatusCode StatusCode { get; } = statusCode;
}

internal sealed class SessionExpiredException() : CabinetApiException("Сессия завершена. Войдите снова.", HttpStatusCode.Unauthorized);
