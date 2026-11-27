using Rezerv.Application.Common.Models;

namespace Rezerv.Application.Services.Interfaces;

public interface ITimetableService
{
    Task<List<TimetableDto>> GetTimetableAsync(int? businessId, DateTime? date);
}