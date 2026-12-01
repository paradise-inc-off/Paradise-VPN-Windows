using System.Net;

namespace ParadiseVPN.Core.Networking;

public class CabinetApiException(string message, HttpStatusCode statusCode = 0) : Exception(message)
{
    public HttpStatusCode StatusCode { get; } = statusCode;
}
