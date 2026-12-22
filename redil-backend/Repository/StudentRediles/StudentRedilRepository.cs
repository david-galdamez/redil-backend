using Microsoft.EntityFrameworkCore;
using redil_backend.Models;

namespace redil_backend.Repository.StudentRediles
{
    public class StudentRedilRepository : IStudentRedilRepository<StudentRedil>
    {
        private RedilDbContext _context;

        public StudentRedilRepository(RedilDbContext context)
        {
            _context = context;
        }

        public async Task Add(StudentRedil entity) =>
            await _context.StudentRediles.AddAsync(entity);

        public async Task<StudentRedil?> GetRelation(int studentId, int redilId)
        {
            return await _context.StudentRediles.FirstOrDefaultAsync(sr => sr.StudentId == studentId && sr.RedilId == redilId);
        }

        public async Task<ICollection<StudentRedil>> GetStudents(int redilId) =>
            await _context.StudentRediles.Where(sr => sr.RedilId == redilId && sr.Active)
                .ToListAsync();

        public async Task DeactivateAllByRedilId(int redilId)
        {
            var relations = await _context.StudentRediles
                .Where(sr => sr.RedilId == redilId && sr.Active)
                .ToListAsync();
            foreach (var r in relations)
                r.Active = false;
        }

        public async Task DeactivateOtherRelations(int studentId, int redilId)
        {
            var relations = await _context.StudentRediles
                .Where(sr => sr.StudentId == studentId && sr.RedilId != redilId && sr.Active)
                .ToListAsync();
            foreach (var r in relations)
                r.Active = false;
        }

        public async Task Save() =>
            await _context.SaveChangesAsync();

        public async Task Update(StudentRedil entity)
        {
            _context.StudentRediles.Attach(entity);
            _context.Entry(entity).State = EntityState.Modified;
        }
    }
}
