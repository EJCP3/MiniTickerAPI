using System;

namespace MiniTicker.Core.Domain.Entities
{
    public class SolicitudRecuperacion
    {
        public Guid Id { get; set; }
        public Guid UsuarioId { get; set; }
        public Usuario Usuario { get; set; } = null!;
        public DateTime FechaSolicitud { get; set; }
        public bool Procesada { get; set; } // True cuando el admin ya la reinició
    }
}