namespace Rezerv.Application.Common.Models;

public class ServiceResult<T>
{
    public bool IsSuccess { get; set; }
    public T? Data { get; set; }
    public string? ErrorCode { get; set; }
    public string? Message { get; set; }

    public static ServiceResult<T> Ok(T data)
        => new() { IsSuccess = true, Data = data };

    public static ServiceResult<T> Fail(string errorCode, string message)
        => new() { IsSuccess = false, ErrorCode = errorCode, Message = message };
}