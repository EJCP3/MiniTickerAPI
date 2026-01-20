namespace MiniTicker.Core.Application.DTOs.Users
{
    public class SolicitudRecuperacionResponseDto
    {
        public Guid Id { get; set; }
        public string UsuarioNombre { get; set; } = string.Empty;
        public string UsuarioEmail { get; set; } = string.Empty;

        public string Area { get; set; } = string.Empty;

        public string Rol { get; set; } = string.Empty;
        public Guid UsuarioId { get; set; }
        public DateTime Fecha { get; set; }
    }
}