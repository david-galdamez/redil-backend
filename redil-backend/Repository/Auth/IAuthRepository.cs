using redil_backend.Dtos;
using redil_backend.Dtos.Auth;
using redil_backend.Dtos.Teacher;
using redil_backend.Models;

namespace redil_backend.Repository.Auth
{
    public interface IAuthRepository<TEntity>
    {
        Task<TEntity?> GetUserByEmail(string email);
        Task<PaginatedResponse<TeacherListDto>> GetAllTeachers(int page, string search, int? redilId = null, int? roleId = null);
        Task<TEntity> GetTeacher(int teacherId);
        Task<TEntity?> GetUserById(int id);
        Task<UserDetailsDto?> GetUserDetailsById(int id);
        Task<bool> TeacherExists(string email);
        Task<bool> TeacherExists(int teacherId);
        Task<bool> IsEmailTaken(string email, int excludedUserId);
        Task Add(TEntity entity);
        Task Update(TEntity entity);
        Task Save();
    }
}
