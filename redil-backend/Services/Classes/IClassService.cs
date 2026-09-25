using redil_backend.Dtos;
using redil_backend.Dtos.Classes;
using redil_backend.Dtos.Redil;
using redil_backend.Dtos.Student;

namespace redil_backend.Services.Classes
{
    public interface IClassService<T, Tr>
    {
        Task<T> RegisterClass(Tr registerClassDto, int redilId, int teacherId);
        Task<ServiceResult<PaginatedResponse<ClassListDto>>> GetClasses(int redilId, int page);
        Task<ServiceResult<PaginatedResponse<ClassStudentDto>>> GetClassStudents(int classId, int page, string search);
        Task<bool> ClassExists(int classId);
        Task<bool> ClassExists(string attendanceToken);
        Task<int?> GetClassRedilId(int classId);
        Task<int?> GetClassRedilId(string attendanceToken);
        Task<ServiceResult<AssistStatusDto>> GetAssistStatus(string attendanceToken);
        Task<ServiceResult<ClassDetailsDto>> GetClassDetail(int classId);
        Task<ServiceResult<string>> PassAssist(int classId);
        Task<bool> AssistTokenExists(string attendanceToken);
        Task<bool> ValidateAssistToken(string attendanceToken);
        Task<T> RegisterAssist(string attendanceToken, RegisterAttendanceDto registerAttendanceDto);
        Task<ServiceResult<string>> RegisterManualAssist(string attendanceToken, RegisterAttendanceDto registerAttendanceDto);
        Task<ServiceResult<PaginatedResponse<RedilClassStatDto>>> GetRedilStats(int? redilId, ClassStatsRequestDto classStatsRequest, int page);
        Task<byte[]?> GetRedilStatsExport(int? redilId, ClassStatsRequestDto classStatsRequest);
        Task<byte[]> GetRedilStatsPdfExport(int? redilId, ClassStatsRequestDto classStatsRequest, StatsExportFiltersDto filters);
    }
}
