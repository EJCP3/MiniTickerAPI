using Microsoft.EntityFrameworkCore;
using MiniTicker.Core.Application.Interfaces.Repositories;
using MiniTicker.Core.Domain.Entities;

namespace MiniTicker.Infrastructure.Persistence.Repositories
{
    public class SolicitudRecuperacionRepository : ISolicitudRecuperacionRepository
    {
        private readonly ApplicationDbContext _context;

        public SolicitudRecuperacionRepository(ApplicationDbContext context)
        {
            _context = context;
        }

        public async Task<bool> ExistePendienteAsync(Guid usuarioId)
        {
            return await _context.Set<SolicitudRecuperacion>()
                .AnyAsync(s => s.UsuarioId == usuarioId && !s.Procesada);
        }

        public async Task AddAsync(SolicitudRecuperacion solicitud)
        {
            await _context.Set<SolicitudRecuperacion>().AddAsync(solicitud);
            await _context.SaveChangesAsync();
        }

        public async Task<List<SolicitudRecuperacion>> GetPendientesConUsuarioAsync()
        {
            return await _context.Set<SolicitudRecuperacion>()
                .Include(s => s.Usuario) // Importante: Include
                .ThenInclude(u => u.Area)
                .Where(s => !s.Procesada)
                .OrderByDescending(s => s.FechaSolicitud)
                .ToListAsync();
        }

        public async Task MarcarComoProcesadasAsync(Guid userId)
        {
            var solicitudes = await _context.Set<SolicitudRecuperacion>()
                .Where(s => s.UsuarioId == userId && !s.Procesada)
                .ToListAsync();

            foreach (var sol in solicitudes)
            {
                sol.Procesada = true;
            }
            // No hacemos SaveChanges aquí si queremos agruparlo con la actualización del usuario,
            // pero para simplificar, puedes hacerlo aquí o dejar que el UnitOfWork lo maneje.
            await _context.SaveChangesAsync();
        }
    }
}