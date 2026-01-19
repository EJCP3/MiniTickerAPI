using System;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using MiniTicker.Core.Application.Interfaces.Services;
using MiniTicker.Core.Application.Users;

namespace MiniTicker.WebApi.Controllers
{
    [ApiController]
    [Authorize(Roles = "Admin,SuperAdmin")]
    [Route("api/users")]
    [Tags("05. Usuarios")]
    public class UserController : ControllerBase
    {
        private readonly IUserService _userService;

        public UserController(IUserService userService)
        {
            _userService = userService ?? throw new ArgumentNullException(nameof(userService));
        }
        [Authorize]
        [HttpGet]
        public async Task<IActionResult> GetAll(CancellationToken cancellationToken)
        {
            var items = await _userService.GetAllAsync(cancellationToken).ConfigureAwait(false);
            return Ok(items);
        }

        [Authorize]
        [HttpGet("{id:guid}")]
        public async Task<IActionResult> GetById(Guid id, CancellationToken cancellationToken)
        {
            var user = await _userService.GetByIdAsync(id, cancellationToken).ConfigureAwait(false);
            if (user == null) return NotFound();
            return Ok(user);
        }

        [HttpPost]
        [Consumes("multipart/form-data")]
        public async Task<IActionResult> Create([FromForm] CreateUserDto dto, CancellationToken cancellationToken)
        {
            if (dto == null) return BadRequest("Datos inválidos.");
            if (string.IsNullOrWhiteSpace(dto.Email)) return BadRequest("El email es obligatorio.");
            if (string.IsNullOrWhiteSpace(dto.Nombre)) return BadRequest("El nombre es obligatorio.");
            if (string.IsNullOrWhiteSpace(dto.Password)) return BadRequest("La contraseña es obligatoria.");

            var created = await _userService.CreateAsync(dto, cancellationToken);
            return CreatedAtAction(nameof(GetById), new { id = created.Id }, created);
        }

        [HttpPut("{id:guid}")]
        public async Task<IActionResult> UpdateUser(Guid id, [FromForm] UpdateUserDto dto)
        {
            var result = await _userService.UpdateAsync(id, dto);
            return Ok(result);
        }


        [HttpPut("{id:guid}/activate")]
        public async Task<IActionResult> Activate(Guid id, CancellationToken cancellationToken)
        {
            await _userService.ActivateAsync(id, cancellationToken).ConfigureAwait(false);
            return NoContent();
        }

        [HttpPut("{id:guid}/deactivate")]
        public async Task<IActionResult> Deactivate(Guid id, CancellationToken cancellationToken)
        {
            await _userService.DeactivateAsync(id, cancellationToken).ConfigureAwait(false);
            return NoContent();
        }


        [HttpDelete("{id:guid}")]

        public async Task<IActionResult> Delete(Guid id, CancellationToken cancellationToken)
        {
            await _userService.DeleteAsync(id, cancellationToken).ConfigureAwait(false);
            return NoContent(); // Retorna 204 si se borró correctamente
        }

     [HttpGet("reset-requests")]
        [Authorize(Roles = "Admin,SuperAdmin")]
        public async Task<IActionResult> GetPendingResets()
        {
            // Delegamos al servicio, NO usamos _context
            var solicitudes = await _userService.GetPendingResetsAsync();
            return Ok(solicitudes);
        }

        [HttpPost("{userId:guid}/admin-reset")]
        [Authorize(Roles = "Admin,SuperAdmin")]
        public async Task<IActionResult> AdminResetPassword(Guid userId)
        {
            try
            {
                // Delegamos al servicio, NO usamos _context
                await _userService.AdminResetPasswordAsync(userId);

                return Ok(new { message = "Contraseña reiniciada a 'MiniTicker2026!'. El usuario deberá cambiarla al entrar." });
            }
            catch (KeyNotFoundException)
            {
                return NotFound("Usuario no encontrado.");
            }
        }
    }
}
