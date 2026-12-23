using System.Net;
using System.Net.Http.Json;
using Microsoft.EntityFrameworkCore;
using redil_backend.Domain.Enums;
using redil_backend.Dtos.Classes;
using redil_backend.Dtos.Groups;
using redil_backend.Dtos.Teacher;
using redil_backend.Models;

namespace redil_backend.Tests
{
    public class AccessTests(ApiFixture api) : IClassFixture<ApiFixture>
    {
        private Task<bool> IsActive(Student student) => api.Db(db =>
            db.StudentRediles.Where(sr => sr.StudentId == student.Id).Select(sr => sr.Active).SingleAsync());

        [Fact]
        public async Task Missing_session_is_401_and_missing_redil_is_403()
        {
            var client = api.SignedIn(await api.AddUser(UserRole.Maestro));
            var stats = new ClassStatsRequestDto(null, DateTime.UtcNow.AddDays(-1), DateTime.UtcNow, null, null);

            Assert.Equal(HttpStatusCode.Unauthorized, (await api.Anonymous().GetAsync("api/class?page=1")).StatusCode);
            // The web signs the user out on a 401
            Assert.Equal(HttpStatusCode.Forbidden, (await client.GetAsync("api/class?page=1")).StatusCode);
            foreach (var path in new[] { "stats?page=1", "stats/export", "stats/export/pdf" })
            {
                Assert.Equal(HttpStatusCode.Forbidden,
                    (await client.PostAsJsonAsync($"api/teacher/redil/{path}", stats)).StatusCode);
            }
        }

        [Fact]
        public async Task A_teacher_only_sees_and_finishes_their_own_redil()
        {
            var redil = await api.AddRedil();
            var otherRedil = await api.AddRedil();
            var own = await api.AddStudent(redil.Id);
            var other = await api.AddStudent(otherRedil.Id);
            var client = api.SignedIn(await api.AddUser(UserRole.Maestro, redil.Id));

            Assert.Equal(HttpStatusCode.Forbidden, (await client.GetAsync($"api/student/redil/{otherRedil.Id}?page=1")).StatusCode);
            Assert.Equal(HttpStatusCode.Forbidden, (await client.PostAsync($"api/redil/{otherRedil.Id}/finish-course", null)).StatusCode);
            Assert.True(await IsActive(other));

            Assert.Equal(HttpStatusCode.OK, (await client.GetAsync($"api/student/redil/{redil.Id}?page=1")).StatusCode);
            Assert.Equal(HttpStatusCode.OK, (await client.PostAsync($"api/redil/{redil.Id}/finish-course", null)).StatusCode);
            Assert.False(await IsActive(own));
        }

        [Fact]
        public async Task Only_admins_manage_teachers_and_groups()
        {
            var client = api.SignedIn(await api.AddUser(UserRole.Maestro, (await api.AddRedil()).Id));

            Assert.Equal(HttpStatusCode.Forbidden, (await client.GetAsync("api/teacher?page=1")).StatusCode);
            Assert.Equal(HttpStatusCode.Forbidden,
                (await client.PostAsJsonAsync("api/groups", new RegisterGroupDto("Forbidden"))).StatusCode);
        }

        [Fact]
        public async Task Duplicates_and_missing_rediles_are_400()
        {
            var admin = api.SignedIn(await api.AddUser(UserRole.Admin));
            var redil = await api.AddRedil();
            var teacher = await api.AddUser(UserRole.Maestro, redil.Id);
            var other = await api.AddUser(UserRole.Maestro);
            var group = await api.AddGroup();

            Task<HttpResponseMessage> Update(string email, int redilId) => admin.PutAsJsonAsync(
                $"api/teacher/{teacher.Id}", new UpdateTeacherDto(teacher.Name, email, redilId, true));

            Assert.Equal(HttpStatusCode.BadRequest, (await Update(other.Email, redil.Id)).StatusCode);
            Assert.Equal(HttpStatusCode.BadRequest, (await Update(teacher.Email, 999999)).StatusCode);
            Assert.Equal(HttpStatusCode.OK, (await Update(teacher.Email, redil.Id)).StatusCode);
            Assert.Equal(HttpStatusCode.BadRequest,
                (await admin.PostAsJsonAsync("api/groups", new RegisterGroupDto(group.Name))).StatusCode);
        }
    }
}
