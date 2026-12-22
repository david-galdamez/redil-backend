using Microsoft.AspNetCore.Identity;
using redil_backend.Domain.Enums;
using redil_backend.Dtos;
using redil_backend.Dtos.Teacher;
using redil_backend.Mappers;
using redil_backend.Models;
using redil_backend.Repository.Auth;
using redil_backend.Repository.Redil;

namespace redil_backend.Services.Teacher
{
    public class TeacherService : ITeacherService<ServiceResult<TeacherDto>, RegisterTeacherDto, UpdateTeacherDto>
    {

        private IAuthRepository<User> _authRepository;
        private IPasswordHasher<User> _passwordHasher;
        private IRedilRepository<Redile> _redilRepository;

        public TeacherService(
            IAuthRepository<User> autoRepository,
            IPasswordHasher<User> passwordHasher,
            IRedilRepository<Redile> redilRepository)
        {
            _authRepository = autoRepository;
            _passwordHasher = passwordHasher;
            _redilRepository = redilRepository;
        }

        public async Task<ServiceResult<TeacherDto>> GetTeacher(int id)
        {
            var teacher = await _authRepository.GetTeacher(id);
            var teacherDto = teacher.ToTeacherDto();

            return ServiceResult<TeacherDto>.Ok(teacherDto);
        }

        public async Task<ServiceResult<PaginatedResponse<TeacherListDto>>> GetTeachers(int page, string search, int? redilId = null, int? roleId = null)
        {
            var teachers = await _authRepository.GetAllTeachers(page, search, redilId, roleId);

            return ServiceResult<PaginatedResponse<TeacherListDto>>.Ok(teachers);
        }

        public async Task<ServiceResult<TeacherDto>> ChangeTeacherPassword(int teacherId, string newPassword)
        {
            var teacher = await _authRepository.GetTeacher(teacherId);
            if(teacher == null)
            {
                return ServiceResult<TeacherDto>.Fail("Maestro no existe.");
            }

            teacher.Password = _passwordHasher.HashPassword(teacher, newPassword);

            await _authRepository.Update(teacher);
            await _authRepository.Save();

            return ServiceResult<TeacherDto>.Ok(teacher.ToTeacherDto());
        }

        public async Task<ServiceResult<TeacherDto>> RegisterTeacher(RegisterTeacherDto registerTeacherDto)
        {
            if (!await _redilRepository.DoesRedilExists(registerTeacherDto.RedilId))
            {
                return ServiceResult<TeacherDto>.Fail("El redil no existe.");
            }

            var teacher = registerTeacherDto.ToTeacherModel(UserRole.Maestro);

            var hashedPassword = _passwordHasher.HashPassword(teacher, registerTeacherDto.Password);

            teacher.Password = hashedPassword;

            await _authRepository.Add(teacher);
            await _authRepository.Save();

            return ServiceResult<TeacherDto>.Ok(teacher.ToTeacherDto());
        }

        public async Task<bool> TeacherExists(string email)
        {
            return await _authRepository.TeacherExists(email);
        }

        public async Task<bool> TeacherExists(int id)
        {
            return await _authRepository.TeacherExists(id);
        }

        public async Task<ServiceResult<TeacherDto>> UpdateTeacher(UpdateTeacherDto updateTeacherDto, int id)
        {
            var teacher = await _authRepository.GetTeacher(id);
            if(teacher == null)
            {
                return ServiceResult<TeacherDto>.Fail("Maestro no existe.");
            }

            if (await _authRepository.IsEmailTaken(updateTeacherDto.Email, id))
            {
                return ServiceResult<TeacherDto>.Fail("Correo electrónico ya registrado.");
            }

            if (updateTeacherDto.RedilId.HasValue && !await _redilRepository.DoesRedilExists(updateTeacherDto.RedilId.Value))
            {
                return ServiceResult<TeacherDto>.Fail("El redil no existe.");
            }

            teacher.Name = updateTeacherDto.Name;
            teacher.Email = updateTeacherDto.Email;
            teacher.RedilId = updateTeacherDto.RedilId;
            teacher.IsActive = updateTeacherDto.IsActive;

            await _authRepository.Update(teacher);
            await _authRepository.Save();

            var teacherDto = teacher.ToTeacherDto();

            return ServiceResult<TeacherDto>.Ok(teacherDto);
        }
    }
}
