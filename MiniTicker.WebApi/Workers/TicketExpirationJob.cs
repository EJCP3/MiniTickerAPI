using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using MiniTicker.Core.Domain.Enums;
using MiniTicker.Core.Domain.Entities;
using MiniTicker.Core.Application.Interfaces.Repositories;

public class TicketExpirationJob : BackgroundService
{
    private readonly IServiceProvider _serviceProvider;
    private readonly ILogger<TicketExpirationJob> _logger;

    public TicketExpirationJob(IServiceProvider serviceProvider, ILogger<TicketExpirationJob> logger)
    {
        _serviceProvider = serviceProvider;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                using (var scope = _serviceProvider.CreateScope())
                {
                    var ticketRepository = scope.ServiceProvider.GetRequiredService<ITicketRepository>();
                    var ticketEventRepository = scope.ServiceProvider.GetRequiredService<ITicketEventRepository>();

                    // 1. Buscar tickets vencidos
                    var ticketsVencidos = await ticketRepository.GetVencidosPendientesAsync();

                    if (ticketsVencidos.Any())
                    {
                        _logger.LogInformation($"⏳ Encontrados {ticketsVencidos.Count} tickets vencidos. Procesando...");

                        var eventosHistorial = new List<TicketEvent>();
                        var fechaActual = DateTime.UtcNow;

                        foreach (var ticket in ticketsVencidos)
                        {
                            var estadoAnterior = ticket.Estado;

                            // Actualizar Ticket
                            ticket.Estado = EstadoTicket.Vencida;
                            ticket.FechaActualizacion = fechaActual;

                            // Crear Evento de Historial
                            var nuevoEvento = new TicketEvent
                            {
                                Id = Guid.NewGuid(),
                                TicketId = ticket.Id,
                                
                                // 👇 IMPORTANTE: Usamos NULL para indicar que fue el Sistema.
                                // Asegúrate que en TicketEvent.cs el UsuarioId sea 'Guid?' (nullable)
                                UsuarioId = null, 
                                
                                TipoEvento = TicketEventType.CambioEstado, 
                                EstadoAnterior = estadoAnterior,
                                EstadoNuevo = EstadoTicket.Vencida,
                                Texto = "Vencimiento automático por falta de resolución.",
                                Fecha = fechaActual
                            };

                            eventosHistorial.Add(nuevoEvento);
                        }

                        // 2. GUARDAR TICKETS (Esto ya te funciona)
                        await ticketRepository.UpdateRangeAsync(ticketsVencidos);
                        _logger.LogInformation("✅ Estados de tickets actualizados correctamente.");

                        // 3. GUARDAR HISTORIAL (Aquí es donde fallaba)
                        try 
                        {
                            await ticketEventRepository.AddRangeAsync(eventosHistorial);
                            _logger.LogInformation("✅ Historial de vencimiento guardado correctamente.");
                        }
                        catch (Exception exHistorial)
                        {
                            // Si falla aquí, verás el error exacto en la consola
                            _logger.LogError(exHistorial, "❌ ERROR AL GUARDAR HISTORIAL (Revisa si UsuarioId permite NULL en DB)");
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "❌ Error general en el Job.");
            }

            // Esperar 10 minutos
            await Task.Delay(TimeSpan.FromMinutes(1), stoppingToken);
        }
    }
}