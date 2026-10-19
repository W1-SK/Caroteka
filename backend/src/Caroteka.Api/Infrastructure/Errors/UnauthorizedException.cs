namespace Caroteka.Api.Infrastructure.Errors;

public sealed class UnauthorizedException(string message) : Exception(message);
