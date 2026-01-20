using System.ComponentModel.DataAnnotations;

namespace MiniTicker.Core.Application.DTOs.Auth
{
    public class SolicitarResetDto
    {
        [Required, EmailAddress]
        public string Email { get; set; } = string.Empty;

        [Required, MinLength(4), MaxLength(4)]
        public string Primeros4DigitosId { get; set; } = string.Empty; // Los 4 números del GUID
    }
}