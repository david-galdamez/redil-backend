using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
using redil_backend.Domain.Enums;
using redil_backend.Models;

namespace redil_backend.Services
{
    public class CurrentUserService
    {
        private readonly RedilDbContext _context;

        public CurrentUserService(RedilDbContext context)
        {
            _context = context;
        }

        public async Task<int?> GetUserRedilId(int userId)
        {
            var user = await _context.Users
                .AsNoTracking()
                .FirstOrDefaultAsync(u => u.Id == userId);
            return user?.RedilId;
        }

        public async Task<bool> CanAccessRedil(ClaimsPrincipal user, int redilId)
        {
            if (user.IsInRole(nameof(UserRole.Admin)))
            {
                return true;
            }

            return await GetUserRedilId(user.GetUserId()) == redilId;
        }
    }
}
