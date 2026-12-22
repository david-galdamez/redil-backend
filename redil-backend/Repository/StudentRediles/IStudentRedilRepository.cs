using redil_backend.Models;

namespace redil_backend.Repository.StudentRediles
{
    public interface IStudentRedilRepository<T>
    {
        Task Add(T entity);
        Task Update(T entity);
        Task<StudentRedil?> GetRelation(int studentId, int redilId);
        Task<ICollection<StudentRedil>> GetStudents(int redilId);
        Task DeactivateAllByRedilId(int redilId);
        Task DeactivateOtherRelations(int studentId, int redilId);
        Task Save();
    }
}
