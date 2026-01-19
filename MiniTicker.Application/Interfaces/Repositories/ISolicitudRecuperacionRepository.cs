using MiniTicker.Core.Domain.Entities;

namespace MiniTicker.Core.Application.Interfaces.Repositories
{
    public interface ISolicitudRecuperacionRepository
    {
        Task<bool> ExistePendienteAsync(Guid usuarioId);
        Task AddAsync(SolicitudRecuperacion solicitud);

        Task<List<SolicitudRecuperacion>> GetPendientesConUsuarioAsync();
    Task MarcarComoProcesadasAsync(Guid usuarioId);
    }
}