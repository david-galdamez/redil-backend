using System.Net;
using System.Net.Http.Json;
using ClosedXML.Excel;
using redil_backend.Domain.Enums;
using redil_backend.Dtos;
using redil_backend.Dtos.Classes;
using redil_backend.Dtos.Redil;
using redil_backend.Models;

namespace redil_backend.Tests
{
    public class StatisticsTests(ApiFixture api) : IClassFixture<ApiFixture>
    {
        private static readonly DateTime Day = new(2026, 3, 10, 0, 0, 0, DateTimeKind.Utc);

        // 18:00 UTC is noon in El Salvador
        private static readonly DateTime Noon = Day.AddHours(18);

        private async Task<(Redile Redil, User Teacher)> Course()
        {
            var redil = await api.AddRedil();
            return (redil, await api.AddUser(UserRole.Maestro, redil.Id));
        }

        private static ClassStatsRequestDto Request(int? redilId = null) => new(redilId, Day, Day, null, null);

        private async Task<List<RedilClassStatDto>> Stats(User user, int? redilId = null, int page = 1)
        {
            var path = user.RoleId == (int)UserRole.Admin ? "api/redil/stats" : "api/teacher/redil/stats";
            var response = await api.SignedIn(user).PostAsJsonAsync($"{path}?page={page}", Request(redilId));
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            return (await response.Api<PaginatedResponse<RedilClassStatDto>>()).Data!.Data.ToList();
        }

        [Fact]
        public async Task Every_class_counts_even_two_on_the_same_day()
        {
            var (redil, teacher) = await Course();
            var both = await api.AddStudent(redil.Id, name: "Both");
            var one = await api.AddStudent(redil.Id, name: "One");
            var first = await api.AddClass(redil.Id, teacher.Id, Noon);
            var second = await api.AddClass(redil.Id, teacher.Id, Noon.AddHours(2));
            await api.AddAttendance(first.Id, both.Id, true);
            await api.AddAttendance(second.Id, both.Id, true);
            await api.AddAttendance(first.Id, one.Id, true);
            await api.AddAttendance(second.Id, one.Id, false);

            Assert.Equal(new[] { ("Both", 100f), ("One", 50f) },
                (await Stats(teacher)).Select(s => (s.Name, s.AttendancePercentage)));
        }

        [Fact]
        public async Task Attendance_counts_when_the_student_enrolled_after_the_class_time()
        {
            var (redil, teacher) = await Course();
            var student = await api.AddStudent(redil.Id, joinedAt: Noon.AddMinutes(30));
            var @class = await api.AddClass(redil.Id, teacher.Id, Noon);
            await api.AddAttendance(@class.Id, student.Id, true);

            Assert.Equal(100f, Assert.Single(await Stats(teacher)).AttendancePercentage);
        }

        [Fact]
        public async Task Past_attendance_counts_after_moving_to_another_redil()
        {
            var (oldRedil, teacher) = await Course();
            var student = await api.AddStudent(oldRedil.Id, active: false);
            var @class = await api.AddClass(oldRedil.Id, teacher.Id, Noon);
            await api.AddAttendance(@class.Id, student.Id, true);
            var admin = await api.AddUser(UserRole.Admin);

            Assert.Equal(100f, Assert.Single(await Stats(admin, oldRedil.Id)).AttendancePercentage);
        }

        [Fact]
        public async Task Days_are_the_ones_of_El_Salvador()
        {
            var (redil, teacher) = await Course();
            var student = await api.AddStudent(redil.Id);
            // 05:59 UTC of the next day is still March 10 in El Salvador; 06:00 UTC is already March 11
            var inside = await api.AddClass(redil.Id, teacher.Id, Day.AddDays(1).AddHours(5).AddMinutes(59));
            var after = await api.AddClass(redil.Id, teacher.Id, Day.AddDays(1).AddHours(6));
            var before = await api.AddClass(redil.Id, teacher.Id, Day.AddHours(5).AddMinutes(59));
            await api.AddAttendance(inside.Id, student.Id, true);
            await api.AddAttendance(after.Id, student.Id, false);
            await api.AddAttendance(before.Id, student.Id, false);

            Assert.Equal(100f, Assert.Single(await Stats(teacher)).AttendancePercentage);
        }

        [Fact]
        public async Task Pages_are_sorted_by_name_and_do_not_repeat_students()
        {
            var (redil, teacher) = await Course();
            var @class = await api.AddClass(redil.Id, teacher.Id, Noon);
            foreach (var n in Enumerable.Range(1, 12).Reverse())
            {
                var student = await api.AddStudent(redil.Id, name: $"Name {n:D2}");
                await api.AddAttendance(@class.Id, student.Id, true);
            }

            var names = (await Stats(teacher)).Concat(await Stats(teacher, page: 2)).Select(s => s.Name);

            Assert.Equal(Enumerable.Range(1, 12).Select(n => $"Name {n:D2}"), names);
        }

        [Fact]
        public async Task A_teacher_only_gets_their_own_redil_even_when_asking_for_another()
        {
            var (redil, teacher) = await Course();
            var (otherRedil, otherTeacher) = await Course();
            var own = await api.AddStudent(redil.Id, name: "Own");
            var other = await api.AddStudent(otherRedil.Id, name: "Other");
            await api.AddAttendance((await api.AddClass(redil.Id, teacher.Id, Noon)).Id, own.Id, true);
            await api.AddAttendance((await api.AddClass(otherRedil.Id, otherTeacher.Id, Noon)).Id, other.Id, true);

            Assert.Equal("Own", Assert.Single(await Stats(teacher, otherRedil.Id)).Name);

            var client = api.SignedIn(teacher);
            var excel = await client.PostAsJsonAsync("api/teacher/redil/stats/export", Request(otherRedil.Id));
            Assert.Equal(HttpStatusCode.OK, excel.StatusCode);
            using var workbook = new XLWorkbook(await excel.Content.ReadAsStreamAsync());
            Assert.Equal(new[] { "Estudiante", "Own" },
                workbook.Worksheet(1).RowsUsed().Select(row => row.Cell(1).GetString()));

            Assert.Equal(HttpStatusCode.Forbidden,
                (await client.PostAsJsonAsync("api/redil/stats?page=1", Request(otherRedil.Id))).StatusCode);
        }

        // The content of the PDF is not checked, only that it is generated
        [Fact]
        public async Task The_pdf_is_generated()
        {
            var (redil, teacher) = await Course();
            var student = await api.AddStudent(redil.Id);
            await api.AddAttendance((await api.AddClass(redil.Id, teacher.Id, Noon)).Id, student.Id, true);

            var pdf = await api.SignedIn(teacher).PostAsJsonAsync("api/teacher/redil/stats/export/pdf", Request());

            Assert.Equal(HttpStatusCode.OK, pdf.StatusCode);
            Assert.Equal("%PDF"u8.ToArray(), (await pdf.Content.ReadAsByteArrayAsync())[..4]);
        }
    }
}
