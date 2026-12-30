using Newtonsoft.Json;

namespace RelchecDesk_SaaS.Models
{
    public class EmpleadoTenantModel
    {
        [JsonProperty("numero")]
        public string Numero { get; set; } = "";

        [JsonProperty("nombre")]
        public string Nombre { get; set; } = "";

        [JsonProperty("puesto")]
        public string Puesto { get; set; } = "";

        [JsonProperty("sucursal")]
        public string Sucursal { get; set; } = "";

        [JsonProperty("tipoJornada")]
        public string TipoJornada { get; set; } = "Completa";

        [JsonProperty("turno")]
        public string Turno { get; set; } = "";

        // Lunes
        [JsonProperty("lunesME")]
        public string LunesME { get; set; } = "";

        [JsonProperty("lunesMS")]
        public string LunesMS { get; set; } = "";

        [JsonProperty("lunesVE")]
        public string LunesVE { get; set; } = "";

        [JsonProperty("lunesVS")]
        public string LunesVS { get; set; } = "";

        // Martes
        [JsonProperty("martesME")]
        public string MartesME { get; set; } = "";

        [JsonProperty("martesMS")]
        public string MartesMS { get; set; } = "";

        [JsonProperty("martesVE")]
        public string MartesVE { get; set; } = "";

        [JsonProperty("martesVS")]
        public string MartesVS { get; set; } = "";

        // Miércoles
        [JsonProperty("miercolesME")]
        public string MiercolesME { get; set; } = "";

        [JsonProperty("miercolesMS")]
        public string MiercolesMS { get; set; } = "";

        [JsonProperty("miercolesVE")]
        public string MiercolesVE { get; set; } = "";

        [JsonProperty("miercolesVS")]
        public string MiercolesVS { get; set; } = "";

        // Jueves
        [JsonProperty("juevesME")]
        public string JuevesME { get; set; } = "";

        [JsonProperty("juevesMS")]
        public string JuevesMS { get; set; } = "";

        [JsonProperty("juevesVE")]
        public string JuevesVE { get; set; } = "";

        [JsonProperty("juevesVS")]
        public string JuevesVS { get; set; } = "";

        // Viernes
        [JsonProperty("viernesME")]
        public string ViernesME { get; set; } = "";

        [JsonProperty("viernesMS")]
        public string ViernesMS { get; set; } = "";

        [JsonProperty("viernesVE")]
        public string ViernesVE { get; set; } = "";

        [JsonProperty("viernesVS")]
        public string ViernesVS { get; set; } = "";

        // Sábado
        [JsonProperty("sabadoME")]
        public string SabadoME { get; set; } = "";

        [JsonProperty("sabadoMS")]
        public string SabadoMS { get; set; } = "";

        [JsonProperty("sabadoVE")]
        public string SabadoVE { get; set; } = "";

        [JsonProperty("sabadoVS")]
        public string SabadoVS { get; set; } = "";

        // Domingo
        [JsonProperty("domingoME")]
        public string DomingoME { get; set; } = "";

        [JsonProperty("domingoMS")]
        public string DomingoMS { get; set; } = "";

        [JsonProperty("domingoVE")]
        public string DomingoVE { get; set; } = "";

        [JsonProperty("domingoVS")]
        public string DomingoVS { get; set; } = "";

        // Métricas
        [JsonProperty("asistencias")]
        public string Asistencias { get; set; } = "";

        [JsonProperty("horasTotales")]
        public string HorasTotales { get; set; } = "";

        // Días laborables (minúsculas en CSV)
        [JsonProperty("diaLunes")]
        public string DiaLunes { get; set; } = "";

        [JsonProperty("diaMartes")]
        public string DiaMartes { get; set; } = "";

        [JsonProperty("diaMiercoles")]
        public string DiaMiercoles { get; set; } = "";

        [JsonProperty("diaJueves")]
        public string DiaJueves { get; set; } = "";

        [JsonProperty("diaViernes")]
        public string DiaViernes { get; set; } = "";

        [JsonProperty("diaSabado")]
        public string DiaSabado { get; set; } = "";

        [JsonProperty("diaDomingo")]
        public string DiaDomingo { get; set; } = "";

        [JsonProperty("origenAlta")]
        public string OrigenAlta { get; set; } = "";

        [JsonIgnore]
        public bool VieneDeDispositivo { get; set; } = false;

        [JsonIgnore]
        public bool PerfilIncompleto =>
            string.IsNullOrWhiteSpace(Turno) ||
            string.IsNullOrWhiteSpace(LunesME) ||
            string.IsNullOrWhiteSpace(HorasTotales);
    }
}