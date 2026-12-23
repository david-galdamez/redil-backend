using System.Net;
using System.Net.Http.Json;
using redil_backend.Domain.Enums;
using redil_backend.Dtos.Classes;
using redil_backend.Dtos.Student;
using redil_backend.Models;

namespace redil_backend.Tests
{
    public class AttendanceTests(ApiFixture api) : IClassFixture<ApiFixture>
    {
        private async Task<(Redile Redil, HttpClient Teacher, Class Class)> Course()
        {
            var redil = await api.AddRedil();
            var user = await api.AddUser(UserRole.Maestro, redil.Id);
            return (redil, api.SignedIn(user), await api.AddClass(redil.Id, user.Id));
        }

        private static async Task<string> Start(HttpClient teacher, int classId)
        {
            var response = await teacher.PutAsync($"api/class/assist/{classId}", null);
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            return (await response.Api<string>()).Data!;
        }

        private Task<HttpResponseMessage> CheckIn(string token, string phone) =>
            api.Anonymous().PostAsJsonAsync($"api/class/assist/register/{token}", new RegisterAttendanceDto(phone, true));

        private static Task<HttpResponseMessage> Mark(HttpClient teacher, string token, string phone, bool attended) =>
            teacher.PutAsJsonAsync($"api/class/assist/manual/{token}", new RegisterAttendanceDto(phone, attended));

        [Fact]
        public async Task Starting_records_every_active_student_as_absent()
        {
            var (redil, teacher, @class) = await Course();
            var active = await api.AddStudent(redil.Id);
            await api.AddStudent(redil.Id, active: false);
            await api.AddStudent((await api.AddRedil()).Id);

            var token = await Start(teacher, @class.Id);

            Assert.Matches("^AST-[A-Z0-9]{8}$", token);
            Assert.Equal(new Dictionary<int, bool> { [active.Id] = false }, await api.Attendance(@class.Id));
        }

        [Fact]
        public async Task Starting_twice_returns_the_same_token_and_keeps_the_records()
        {
            var (redil, teacher, @class) = await Course();
            var student = await api.AddStudent(redil.Id);
            var token = await Start(teacher, @class.Id);
            await CheckIn(token, student.Phone!);

            Assert.Equal(token, await Start(teacher, @class.Id));
            Assert.Equal(new Dictionary<int, bool> { [student.Id] = true }, await api.Attendance(@class.Id));
        }

        [Fact]
        public async Task Expired_attendance_is_not_reopened()
        {
            var (redil, teacher, @class) = await Course();
            await Start(teacher, @class.Id);
            await api.ExpireAttendance(@class.Id);
            await api.AddStudent(redil.Id);

            var response = await teacher.PutAsync($"api/class/assist/{@class.Id}", null);

            Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
            Assert.Empty(await api.Attendance(@class.Id));
        }

        [Fact]
        public async Task A_student_checks_in_once_without_signing_in()
        {
            var (redil, teacher, @class) = await Course();
            var student = await api.AddStudent(redil.Id);
            var token = await Start(teacher, @class.Id);

            Assert.Equal(HttpStatusCode.OK, (await CheckIn(token, $" {student.Phone} ")).StatusCode);
            Assert.True((await api.Attendance(@class.Id))[student.Id]);
            Assert.Equal(HttpStatusCode.BadRequest, (await CheckIn(token, student.Phone!)).StatusCode);
        }

        [Fact]
        public async Task A_student_enrolled_after_the_start_cannot_check_in()
        {
            var (redil, teacher, @class) = await Course();
            var token = await Start(teacher, @class.Id);
            var group = await api.AddGroup();
            var enrollment = await api.Anonymous().PostAsJsonAsync(
                $"api/student/register/{redil.Code}", new RegisterStudentDto("Late", "7999-0001", false, group.Id));
            Assert.Equal(HttpStatusCode.OK, enrollment.StatusCode);

            Assert.Equal(HttpStatusCode.BadRequest, (await CheckIn(token, "7999-0001")).StatusCode);
            Assert.Empty(await api.Attendance(@class.Id));
        }

        [Fact]
        public async Task After_the_link_expires_only_the_teacher_can_mark()
        {
            var (redil, teacher, @class) = await Course();
            var student = await api.AddStudent(redil.Id);
            var token = await Start(teacher, @class.Id);
            await api.ExpireAttendance(@class.Id);

            Assert.Equal(HttpStatusCode.Conflict, (await CheckIn(token, student.Phone!)).StatusCode);
            Assert.False((await api.Attendance(@class.Id))[student.Id]);

            Assert.Equal(HttpStatusCode.OK, (await Mark(teacher, token, student.Phone!, true)).StatusCode);
            Assert.True((await api.Attendance(@class.Id))[student.Id]);

            Assert.Equal(HttpStatusCode.OK, (await Mark(teacher, token, student.Phone!, false)).StatusCode);
            Assert.False((await api.Attendance(@class.Id))[student.Id]);
        }

        [Fact]
        public async Task The_public_link_does_not_expose_students()
        {
            var (redil, teacher, @class) = await Course();
            var student = await api.AddStudent(redil.Id);
            var token = await Start(teacher, @class.Id);

            var response = await api.Anonymous().GetAsync($"api/class/assist/{token}");
            var body = await response.Content.ReadAsStringAsync();

            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            Assert.Contains(redil.Name, body);
            Assert.DoesNotContain(student.Phone!, body);
            Assert.DoesNotContain(student.Name, body);
        }

        [Fact]
        public async Task A_teacher_cannot_manage_the_attendance_of_another_redil()
        {
            var (redil, teacher, @class) = await Course();
            var student = await api.AddStudent(redil.Id);
            var (_, other, _) = await Course();

            Assert.Equal(HttpStatusCode.Forbidden, (await other.PutAsync($"api/class/assist/{@class.Id}", null)).StatusCode);

            var token = await Start(teacher, @class.Id);
            Assert.Equal(HttpStatusCode.Forbidden, (await Mark(other, token, student.Phone!, true)).StatusCode);
            Assert.Equal(HttpStatusCode.Forbidden, (await other.GetAsync($"api/class/{@class.Id}/students?page=1")).StatusCode);
            Assert.False((await api.Attendance(@class.Id))[student.Id]);
        }
    }
}
