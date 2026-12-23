using System.Net.Http.Headers;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Npgsql;
using redil_backend.Domain.Enums;
using redil_backend.Dtos.Auth;
using redil_backend.Dtos.Responses;
using redil_backend.Models;
using redil_backend.Services;

namespace redil_backend.Tests
{
    // Runs the real API with its own database, one per test class.
    // By default the database is in memory. With TEST_POSTGRES (a server connection string, used in CI)
    // it creates a new PostgreSQL database, applies the migrations and drops it at the end.
    public class ApiFixture : WebApplicationFactory<RedilDbContext>, IAsyncLifetime
    {
        public const string JwtSecret = "jwt-secret-used-only-by-the-automated-tests";
        public const string AdminApiKey = "admin-key-used-only-by-the-automated-tests";
        public const string Password = "Password1_";

        private readonly string _databaseName = $"redil_test_{Guid.NewGuid():N}";
        private readonly string? _postgres = Environment.GetEnvironmentVariable("TEST_POSTGRES");
        private int _sequence;

        protected override void ConfigureWebHost(IWebHostBuilder builder)
        {
            // Not "Development", so user-secrets (the shared database) are never loaded
            builder.UseEnvironment("Testing");
            builder.UseSetting("ConnectionStrings:Default", "");
            builder.UseSetting("Jwt:Secret", JwtSecret);
            builder.UseSetting("Jwt:Issuer", "tests");
            builder.UseSetting("Jwt:Audience", "tests");
            builder.UseSetting("Jwt:ExpirationInMinutes", "60");
            builder.UseSetting("Admin:ApiKey", AdminApiKey);

            builder.ConfigureServices(services =>
            {
                services.RemoveAll<DbContextOptions<RedilDbContext>>();
                services.AddDbContext<RedilDbContext>(options =>
                {
                    if (string.IsNullOrEmpty(_postgres))
                    {
                        options.UseInMemoryDatabase(_databaseName);
                    }
                    else
                    {
                        // The name is always a new one, so an existing database is never touched
                        options.UseNpgsql(new NpgsqlConnectionStringBuilder(_postgres) { Database = _databaseName }.ConnectionString);
                    }
                });
            });
        }

        public Task InitializeAsync() => Db(async db =>
        {
            if (db.Database.IsRelational())
            {
                await db.Database.MigrateAsync();
            }
            else
            {
                await db.Database.EnsureCreatedAsync();
            }
        });

        async Task IAsyncLifetime.DisposeAsync()
        {
            await Db(db => db.Database.EnsureDeletedAsync());
            await base.DisposeAsync();
        }

        // Every call uses a new context, so tests read what was really saved
        public async Task Db(Func<RedilDbContext, Task> action)
        {
            using var scope = Services.CreateScope();
            await action(scope.ServiceProvider.GetRequiredService<RedilDbContext>());
        }

        public async Task<T> Db<T>(Func<RedilDbContext, Task<T>> query)
        {
            using var scope = Services.CreateScope();
            return await query(scope.ServiceProvider.GetRequiredService<RedilDbContext>());
        }

        public int Next() => Interlocked.Increment(ref _sequence);

        private async Task<T> Save<T>(T entity) where T : class
        {
            await Db(async db =>
            {
                db.Add(entity);
                await db.SaveChangesAsync();
            });
            return entity;
        }

        // --- test data ---

        public Task<Redile> AddRedil()
        {
            var n = Next();
            return Save(new Redile { Name = $"Redil {n}", Code = $"RDL-{n:D8}", NumCourse = n });
        }

        public Task<Group> AddGroup() => Save(new Group { Name = $"Group {Next()}" });

        public async Task<User> AddUser(UserRole role, int? redilId = null)
        {
            var user = new User
            {
                Name = $"User {Next()}",
                Email = $"user{Next()}@example.com",
                RoleId = (int)role,
                RedilId = redilId,
                CreatedAt = DateTime.UtcNow
            };

            using var scope = Services.CreateScope();
            user.Password = scope.ServiceProvider.GetRequiredService<IPasswordHasher<User>>().HashPassword(user, Password);
            return await Save(user);
        }

        public async Task<Student> AddStudent(int redilId, bool active = true, string? name = null, DateTime? joinedAt = null)
        {
            var group = await AddGroup();
            var student = await Save(new Student
            {
                Name = name ?? $"Student {Next()}",
                Phone = $"7000-{Next():D4}",
                GroupId = group.Id,
                CreatedAt = DateTime.UtcNow
            });

            await Save(new StudentRedil
            {
                StudentId = student.Id,
                RedilId = redilId,
                JoinedAt = joinedAt ?? DateTime.UtcNow.AddYears(-1)
            });

            if (!active)
            {
                await Db(async db =>
                {
                    (await db.StudentRediles.SingleAsync(sr => sr.StudentId == student.Id)).Active = false;
                    await db.SaveChangesAsync();
                });
            }

            return student;
        }

        public Task<Class> AddClass(int redilId, int teacherId, DateTime? date = null) => Save(new Class
        {
            RedilId = redilId,
            TeacherId = teacherId,
            ClassDate = date ?? DateTime.UtcNow,
            ClassDescription = $"Class {Next()}"
        });

        public Task AddAttendance(int classId, int studentId, bool attended) =>
            Save(new ClassDetail { ClassId = classId, StudentId = studentId, Attendance = attended });

        public Task ExpireAttendance(int classId) => Db(async db =>
        {
            (await db.Classes.SingleAsync(c => c.Id == classId)).ExpiresAt = DateTime.UtcNow.AddMinutes(-1);
            await db.SaveChangesAsync();
        });

        public Task<Dictionary<int, bool>> Attendance(int classId) => Db(db =>
            db.ClassDetails.Where(cd => cd.ClassId == classId).ToDictionaryAsync(cd => cd.StudentId, cd => cd.Attendance));

        // --- clients ---

        // Without a session, like the students
        public HttpClient Anonymous() => CreateClient();

        public HttpClient SignedIn(User user)
        {
            var token = Services.GetRequiredService<TokenProvider>()
                .CreateToken(new UserDto(user.Id, user.Name, user.Email, (UserRole)user.RoleId, user.RedilId));
            var client = CreateClient();
            client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
            return client;
        }
    }

    public static class ResponseExtensions
    {
        public static async Task<ApiResponse<T>> Api<T>(this HttpResponseMessage response) =>
            (await response.Content.ReadFromJsonAsync<ApiResponse<T>>())!;
    }
}
