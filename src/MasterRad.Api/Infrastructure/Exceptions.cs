namespace MasterRad.Api.Infrastructure;

/// <summary>The requested record does not exist (HTTP 404).</summary>
public class NotFoundException(string message) : Exception(message);

/// <summary>The operation would break a key or a relationship (HTTP 409).</summary>
public class ConflictException(string message, Exception? innerException = null)
    : Exception(message, innerException);
