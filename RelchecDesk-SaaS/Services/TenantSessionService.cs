namespace RelchecDesk_SaaS.Services
{
    public class TenantSessionService
    {
        public string? TenantId { get; private set; }
        public string? NombreEmpresa { get; private set; }
        public bool EsSuperAdmin { get; private set; }
        public bool EstaAutenticado => !string.IsNullOrEmpty(TenantId) || EsSuperAdmin;

        public void IniciarSesion(string tenantId, string nombreEmpresa, bool esSuperAdmin = false)
        {
            // Normalizamos el TenantId en minúsculas para garantizar concordancia absoluta con los nodos de Firebase (/companies)
            TenantId = esSuperAdmin ? tenantId?.Trim() : tenantId?.Trim().ToLower();
            NombreEmpresa = nombreEmpresa;
            EsSuperAdmin = esSuperAdmin;
        }

        public void CerrarSesion()
        {
            TenantId = null;
            NombreEmpresa = null;
            EsSuperAdmin = false;
        }
    }
}