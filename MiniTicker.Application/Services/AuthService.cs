using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;
using Microsoft.Extensions.Configuration;
using Microsoft.IdentityModel.Tokens;
using MiniTicker.Core.Application.Auth;
using MiniTicker.Core.Application.Interfaces.Repositories;
using MiniTicker.Core.Application.Interfaces.Services;
using MiniTicker.Core.Domain.Entities;
using Microsoft.AspNetCore.Http;
using MiniTicker.Core.Application.Users;
using MiniTicker.Core.Application.DTOs.Auth;

namespace MiniTicker.Core.Application.Services
{
    public class AuthService : IAuthService
    {
        private readonly IUserRepository _userRepository;
        private readonly IPasswordHasher _passwordHasher;
        private readonly IConfiguration _configuration;
        private readonly IHttpContextAccessor _httpContextAccessor;
        private readonly ISystemEventRepository _eventRepository;

        private readonly IFileStorageService _fileStorageService;

        private readonly ISolicitudRecuperacionRepository _solicitudRepo;

        public AuthService(
            IUserRepository userRepository,
            IPasswordHasher passwordHasher,
            IConfiguration configuration,
            IHttpContextAccessor httpContextAccessor, ISystemEventRepository eventRepository, IFileStorageService fileStorageService, ISolicitudRecuperacionRepository solicitudRepo)
        {
            _userRepository = userRepository
                ?? throw new ArgumentNullException(nameof(userRepository));
            _passwordHasher = passwordHasher
                ?? throw new ArgumentNullException(nameof(passwordHasher));
            _configuration = configuration
                ?? throw new ArgumentNullException(nameof(configuration));
            _eventRepository = eventRepository ?? throw new ArgumentNullException(nameof(eventRepository));
            _httpContextAccessor = httpContextAccessor ?? throw new ArgumentNullException(nameof(httpContextAccessor));
            _fileStorageService = fileStorageService ?? throw new ArgumentNullException(nameof(fileStorageService));
            _solicitudRepo = solicitudRepo ?? throw new ArgumentNullException(nameof(solicitudRepo));
        }

        // =====================================================
        // LOGIN
        // =====================================================
        public async Task<LoginResponseDto> LoginAsync(LoginRequestDto dto)
        {
            var usuario = await _userRepository.GetByEmailAsync(dto.Email);

            // 2. Validar solo si existe (Seguridad: no revelar si el email es válido o no)

            // 2. Si no existe, error genérico (por seguridad)
            if (usuario == null)
            {
                throw new UnauthorizedAccessException("CREDENTIALS_INVALID");
            }

            // 3. Si existe pero está desactivado, mensaje específico
            if (!usuario.Activo)
            {
                // Lanzamos una excepción que podamos identificar en el Controller
                throw new InvalidOperationException("USER_LOCKED");
            }

            // 4. Si está activo, verificar la contraseña
            if (!_passwordHasher.Verify(dto.Password, usuario.PasswordHash))
            {
                throw new UnauthorizedAccessException("CREDENTIALS_INVALID");
            }


            string fotoUrlCompleta = null;
            if (!string.IsNullOrEmpty(usuario.FotoPerfilUrl))
            {
                var request = _httpContextAccessor.HttpContext?.Request;
                if (request != null)
                {
                    var baseUrl = $"{request.Scheme}://{request.Host}";
                    fotoUrlCompleta = $"{baseUrl}/{usuario.FotoPerfilUrl.TrimStart('/')}";
                }
            }

            // Registrar evento de login
            await _eventRepository.AddAsync(new SystemEvent
            {
                Tipo = Core.Domain.Enums.SystemEventType.Login,
                Detalles = $"Usuario {usuario.Email} inició sesión.",
                Fecha = DateTime.UtcNow,
                UsuarioId = usuario.Id
            });

            var token = GenerateJwtToken(usuario);

            return new LoginResponseDto
            {
                Token = token,
                DebeCambiarPassword = usuario.DebeCambiarPassword,
                // Agrega esta propiedad a tu LoginResponseDto si no existe
                User = new UserDto
                {
                    Id = usuario.Id,
                    Nombre = usuario.Nombre,
                    Email = usuario.Email,
                    Rol = usuario.Rol.ToString(),
                    FotoPerfilUrl = fotoUrlCompleta,
                    FechaCreacion = usuario.FechaCreacion,
                    // AÑADE ESTAS DOS LÍNEAS 👇
                    AreaId = usuario.AreaId,
                    AreaNombre = usuario.Area?.Nombre,


                }
            };
        }

        public async Task<string> CompleteSetupAsync(Guid userId, InitialSetupRequest request)
        {
            // 1. Buscar al usuario
            var usuario = await _userRepository.GetByIdAsync(userId)
                ?? throw new KeyNotFoundException("Usuario no encontrado");

            // 2. Actualizar Password
            usuario.PasswordHash = BCrypt.Net.BCrypt.HashPassword(request.NewPassword);

            // ==============================================================================
            // ✅ AQUÍ FALTA ESTO: Si no pones este bloque, la foto nunca se guarda
            // ==============================================================================
            if (request.FotoPerfil != null)
            {
                // Guardamos el archivo físico y actualizamos la ruta en el objeto usuario
                usuario.FotoPerfilUrl = await _fileStorageService.UploadAsync(request.FotoPerfil, "usuarios");
            }
            // ==============================================================================

            // 3. Desbloquear usuario
            usuario.DebeCambiarPassword = false;

            // 4. Guardar cambios en Base de Datos
            await _userRepository.UpdateAsync(usuario);

            // 5. Generar URL completa para responder al frontend
            string fotoUrlResponse = usuario.FotoPerfilUrl;

            if (!string.IsNullOrEmpty(usuario.FotoPerfilUrl))
            {
                var httpRequest = _httpContextAccessor.HttpContext?.Request;
                if (httpRequest != null)
                {
                    var baseUrl = $"{httpRequest.Scheme}://{httpRequest.Host}";
                    fotoUrlResponse = $"{baseUrl}/{usuario.FotoPerfilUrl.TrimStart('/')}";
                }
            }

            return fotoUrlResponse ?? string.Empty;
        }
        public async Task LogoutAsync()
        {
            // 1. Obtenemos el ID del usuario actual usando el HttpContextAccessor que ya tienes inyectado
            var user = _httpContextAccessor.HttpContext?.User;

            // Buscamos el claim "sub" (Subject) o NameIdentifier que guardamos en el token
            var userIdStr = user?.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value
                            ?? user?.FindFirst("sub")?.Value;

            if (Guid.TryParse(userIdStr, out Guid userId))
            {
                // 2. Registramos el evento
                await _eventRepository.AddAsync(new SystemEvent
                {
                    UsuarioId = userId,
                    Tipo = Core.Domain.Enums.SystemEventType.Logout,
                    Detalles = "Cierre de sesión voluntario",
                    Fecha = DateTime.UtcNow
                });
            }
        }

        // =====================================================
        // JWT
        // =====================================================
        private string GenerateJwtToken(Usuario usuario)
        {
            var key = _configuration["Jwt:Key"]
                ?? throw new InvalidOperationException("Jwt:Key no configurado.");

            var issuer = _configuration["Jwt:Issuer"];
            var audience = _configuration["Jwt:Audience"];
            var expireMinutes = int.TryParse(
                _configuration["Jwt:ExpireMinutes"],
                out var minutes
            ) ? minutes : 60;

            var claims = new List<Claim>
{
    // Usamos estándares JWT: 'sub' es el ID del usuario
    new Claim(JwtRegisteredClaimNames.Sub, usuario.Id.ToString()),
    new Claim(JwtRegisteredClaimNames.Jti, Guid.NewGuid().ToString()),
    
    // Claims personalizados con nombres cortos
    new Claim("email", usuario.Email),
    new Claim("nombre", usuario.Nombre),
    new Claim("role", usuario.Rol.ToString()),
    new Claim("areaId", usuario.AreaId?.ToString() ?? string.Empty)
};

            var securityKey = new SymmetricSecurityKey(
                Encoding.UTF8.GetBytes(key)
            );

            var credentials = new SigningCredentials(
                securityKey,
                SecurityAlgorithms.HmacSha256
            );

            var token = new JwtSecurityToken(
                issuer: issuer,
                audience: audience,
                claims: claims,
                expires: DateTime.UtcNow.AddMinutes(expireMinutes),
                signingCredentials: credentials
            );

            return new JwtSecurityTokenHandler().WriteToken(token);
        }

        public async Task RequestPasswordResetAsync(SolicitarResetDto dto)
        {
            // 1. Buscar usuario (usando repositorio existente)
            var usuario = await _userRepository.GetByEmailAsync(dto.Email);

            if (usuario == null) return; // Silent fail por seguridad

            // 2. Validar ID
            var idString = usuario.Id.ToString();
            var primerosCuatro = idString.Substring(0, 4);
            if (!primerosCuatro.Equals(dto.Primeros4DigitosId, StringComparison.OrdinalIgnoreCase))
                return;

            // 3. Verificar pendiente y guardar
            // AQUÍ es donde usarías el repositorio de solicitudes o el contexto
            // Ejemplo simplificado:
            var existe = await _solicitudRepo.ExistePendienteAsync(usuario.Id);
            if (!existe)
            {
                var solicitud = new SolicitudRecuperacion
                {
                    Id = Guid.NewGuid(),
                    UsuarioId = usuario.Id,
                    FechaSolicitud = DateTime.UtcNow
                };
                await _solicitudRepo.AddAsync(solicitud);
            }
        }
    }
}
