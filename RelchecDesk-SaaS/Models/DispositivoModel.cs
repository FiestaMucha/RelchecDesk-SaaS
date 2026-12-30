namespace RelchecDesk_Saas.Models
{
    public class DispositivoModel
    {
        public string DeviceId { get; set; } = string.Empty;         // Ej. "a1913a6d11c8ea61"
        public string Alias { get; set; } = string.Empty;             // Ej. "Moto G84"
        public string Marca { get; set; } = string.Empty;             // Ej. "motorola"
        public string Modelo { get; set; } = string.Empty;            // Ej. "moto g84 5G"
        public bool Autorizado { get; set; }                          // true / false
        public string FechaInstalacion { get; set; } = string.Empty;  // Ej. "2026-10-27"
        public string FechaFinLicencia { get; set; } = string.Empty;  // Ej. "2026-11-01"
    }
}