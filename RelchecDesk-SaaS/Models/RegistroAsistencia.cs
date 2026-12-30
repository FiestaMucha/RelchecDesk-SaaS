namespace RelchecDesk_SaaS.Models
{
    public class RegistroAsistencia
    {
        public string TenantId { get; set; } = string.Empty;
        public string DeviceId { get; set; } = string.Empty;
        public string EmpleadoId { get; set; } = string.Empty;
        public string Fecha { get; set; } = string.Empty;

        public string Nombre { get; set; } = string.Empty;
        public string Puesto { get; set; } = string.Empty;
        public string Sucursal { get; set; } = string.Empty;
        public string TipoJornada { get; set; } = string.Empty;

        public string Entrada { get; set; } = string.Empty;
        public string Salida { get; set; } = string.Empty;
        public string InicioDescanso { get; set; } = string.Empty;
        public string FinDescanso { get; set; } = string.Empty;

        public string FotoPath { get; set; } = string.Empty;
        public string FotoUrl { get; set; } = string.Empty;
    }
}