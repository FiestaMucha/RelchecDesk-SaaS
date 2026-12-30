namespace RelchecDesk_SaaS.Models
{
    public class EmpresaModel
    {
        public string Alias { get; set; } = string.Empty;             // Ej. "brams", "aramos"
        public string Nombre { get; set; } = string.Empty;            // Ej. "brams" o "Abarrotes Ramos"
        public bool Activa { get; set; }                              // true / false
        public string CodigoActivacion { get; set; } = string.Empty;  // Ej. "BRAMS2026"
        public string FechaCreacion { get; set; } = string.Empty;     // Ej. "2026-10-27"
        public string FechaFinLicencia { get; set; } = string.Empty;  // Ej. "2026-11-02"
    }
}