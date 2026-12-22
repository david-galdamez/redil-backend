using System.Net;
using System.Net.Http.Json;
using Microsoft.EntityFrameworkCore;
using redil_backend.Dtos.Student;
using redil_backend.Models;

namespace redil_backend.Tests
{
    public class EnrollmentTests(ApiFixture api) : IClassFixture<ApiFixture>
    {
        private Task<HttpResponseMessage> Enroll(string code, RegisterStudentDto student) =>
            api.Anonymous().PostAsJsonAsync($"api/student/register/{code}", student);

        private Task<List<StudentRedil>> Enrollments(string phone) => api.Db(db =>
            db.StudentRediles.Where(sr => sr.Student.Phone == phone).OrderBy(sr => sr.Id).ToListAsync());

        [Fact]
        public async Task A_new_student_is_active_and_the_phone_is_trimmed()
        {
            var redil = await api.AddRedil();
            var group = await api.AddGroup();

            var response = await Enroll(redil.Code, new RegisterStudentDto("New", " 7100-0001 ", true, group.Id));

            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            var enrollment = Assert.Single(await Enrollments("7100-0001"));
            Assert.Equal(redil.Id, enrollment.RedilId);
            Assert.True(enrollment.Active);
        }

        [Fact]
        public async Task An_existing_phone_updates_the_student_and_moves_them_to_the_last_redil()
        {
            var first = await api.AddRedil();
            var second = await api.AddRedil();
            var group = await api.AddGroup();
            var student = await api.AddStudent(first.Id);

            var response = await Enroll(second.Code, new RegisterStudentDto("New name", student.Phone!, true, group.Id));

            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            Assert.Equal(
                new[] { (first.Id, false), (second.Id, true) },
                (await Enrollments(student.Phone!)).Select(sr => (sr.RedilId, sr.Active)));

            var saved = await api.Db(db => db.Students.SingleAsync(s => s.Phone == student.Phone));
            Assert.Equal((student.Id, "New name", true, group.Id), (saved.Id, saved.Name, saved.IsServer, saved.GroupId));
        }

        [Fact]
        public async Task Enrolling_again_reactivates_the_student_and_keeps_the_original_date()
        {
            var redil = await api.AddRedil();
            var joinedAt = new DateTime(2026, 1, 10, 12, 0, 0, DateTimeKind.Utc);
            var student = await api.AddStudent(redil.Id, active: false, joinedAt: joinedAt);

            var response = await Enroll(redil.Code, new RegisterStudentDto(student.Name, student.Phone!, false, student.GroupId));

            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            var enrollment = Assert.Single(await Enrollments(student.Phone!));
            Assert.True(enrollment.Active);
            Assert.Equal(joinedAt, enrollment.JoinedAt);
        }

        [Fact]
        public async Task An_unknown_code_or_group_creates_nothing()
        {
            var redil = await api.AddRedil();
            var group = await api.AddGroup();

            Assert.Equal(HttpStatusCode.BadRequest,
                (await Enroll("RDL-UNKNOWN0", new RegisterStudentDto("Nobody", "7100-0099", false, group.Id))).StatusCode);
            Assert.Equal(HttpStatusCode.BadRequest,
                (await Enroll(redil.Code, new RegisterStudentDto("Nobody", "7100-0099", false, 999999))).StatusCode);
            Assert.False(await api.Db(db => db.Students.AnyAsync(s => s.Phone == "7100-0099")));
        }
    }
}
