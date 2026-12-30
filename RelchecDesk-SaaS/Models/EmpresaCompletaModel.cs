using System.Collections.Generic;

namespace RelchecDesk_Saas.Models
{
    public class EmpresaCompletaModel
    {
        // Datos de companies_directory
        public string Alias { get; set; } = string.Empty;             // Ej. "brams"[cite: 3]
        public string Nombre { get; set; } = string.Empty;            // Ej. "brams"[cite: 3]
        public bool Activa { get; set; }                              // true / false[cite: 3]
        public string CodigoActivacion { get; set; } = string.Empty;  // Ej. "BRAMS2026"[cite: 3]
        public string FechaCreacion { get; set; } = string.Empty;     // Ej. "2026-10-27"[cite: 3]
        public string FechaFinLicencia { get; set; } = string.Empty;  // Ej. "2026-11-02"[cite: 3]

        // Listas relacionadas dentro de companies/{alias}/
        public Dictionary<string, DispositivoModel> Dispositivos { get; set; } = new();
        public Dictionary<string, EmpleadoModel> Empleados { get; set; } = new();
    }

    public class EmpleadoModel
    {
        public string Numero { get; set; } = string.Empty;          // Ej. "112233"[cite: 3]
        public string Nombre { get; set; } = string.Empty;          // Ej. "Juan"[cite: 3]
        public string Puesto { get; set; } = string.Empty;          // Ej. "Supervisor"[cite: 3]
        public string Sucursal { get; set; } = string.Empty;        // Ej. "Matriz"[cite: 3]
        public string TipoJornada { get; set; } = string.Empty;     // Ej. "Corrida"[cite: 3]
    }
}