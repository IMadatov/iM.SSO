namespace iM.SSO.Shared.Errors;

public sealed class AppException : Exception
{
    public AppException(int statusCode, string errorKey, string message)
        : base(message)
    {
        StatusCode = statusCode;
        ErrorKey = errorKey;
    }

    public int StatusCode { get; }
    public string ErrorKey { get; }

    public static AppException Unauthorized() =>
        new(401, ErrorKeys.Unauthorized, "Unauthorized");

    public static AppException NotFound(string errorKey) =>
        new(404, errorKey, "Not found");

    public static AppException Conflict(string errorKey) =>
        new(409, errorKey, "Conflict");
}