using System.Globalization;
using RelchecDesk_SaaS.Models;

namespace RelchecDesk_SaaS.Services
{
    public class ConfiguracionAsistenciaTenant
    {
        public int ToleranciaRetardoMinutos { get; set; } = 10;
        public bool GenerarDescansosEnMemoria { get; set; } = true;
        public bool DetectarFaltasPorBrincoDia { get; set; } = true;
        public string ActualizadoEn { get; set; } = "";
    }

    public enum EstadoCampoAsistencia
    {
        Normal,
        Retardo,
        Anticipado,
        Faltante,
        Descanso
    }

    public class EvaluacionAsistenciaFila
    {
        public RegistroAsistencia Registro { get; set; } = new();
        public bool EsSintetico { get; set; }
        public string Tag { get; set; } = ""; // "Descanso", "Falta", ""
        public string StatusResumen { get; set; } = "OK";

        public EstadoCampoAsistencia EstadoEntrada { get; set; } = EstadoCampoAsistencia.Normal;
        public EstadoCampoAsistencia EstadoInicioDescanso { get; set; } = EstadoCampoAsistencia.Normal;
        public EstadoCampoAsistencia EstadoFinDescanso { get; set; } = EstadoCampoAsistencia.Normal;
        public EstadoCampoAsistencia EstadoSalida { get; set; } = EstadoCampoAsistencia.Normal;
    }

    public static class AsistenciaEvaluadorService
    {
        public static string ClaseCssCampo(EstadoCampoAsistencia estado) => estado switch
        {
            EstadoCampoAsistencia.Retardo => "cell-retardo",
            EstadoCampoAsistencia.Anticipado => "cell-anticipado",
            EstadoCampoAsistencia.Faltante => "cell-faltante",
            EstadoCampoAsistencia.Descanso => "cell-descanso",
            _ => ""
        };

        public static string EstiloInlineModal(EstadoCampoAsistencia estado) => estado switch
        {
            EstadoCampoAsistencia.Retardo => "background-color: #FEF9C3; border-color: #FDE047; color: #854D0E;",
            EstadoCampoAsistencia.Anticipado => "background-color: #FEE2E2; border-color: #FCA5A5; color: #991B1B;",
            EstadoCampoAsistencia.Faltante => "background-color: #FEE2E2; border-color: #FCA5A5; color: #991B1B;",
            _ => "background-color: #f8fafc; border-color: #cbd5e1; color: #0f172a;"
        };

        public static string HexFondoExcel(EstadoCampoAsistencia estado) => estado switch
        {
            EstadoCampoAsistencia.Retardo => "#FEF9C3",
            EstadoCampoAsistencia.Anticipado => "#FEE2E2",
            EstadoCampoAsistencia.Faltante => "#FEE2E2",
            EstadoCampoAsistencia.Descanso => "#E0F2FE",
            _ => "#FFFFFF"
        };

        public static EvaluacionAsistenciaFila EvaluarRegistro(
            RegistroAsistencia reg,
            EmpleadoTenantModel? empleado,
            ConfiguracionAsistenciaTenant config)
        {
            var res = new EvaluacionAsistenciaFila { Registro = reg };
            int tolerancia = Math.Max(0, config?.ToleranciaRetardoMinutos ?? 10);

            if (empleado == null)
            {
                res.StatusResumen = "OK";
                return res;
            }

            if (!TryParseFecha(reg.Fecha, out var fecha))
            {
                res.StatusResumen = "OK";
                return res;
            }

            var (ofME, ofMS, ofVE, ofVS, tieneHorarioDia) = ObtenerHorarioOficialDia(empleado, fecha.DayOfWeek);

            bool esCorrida = !string.IsNullOrWhiteSpace(reg.TipoJornada)
                ? reg.TipoJornada.Trim().Equals("CORRIDA", StringComparison.OrdinalIgnoreCase)
                : (empleado.TipoJornada ?? "").Trim().Equals("CORRIDA", StringComparison.OrdinalIgnoreCase);

            if (!tieneHorarioDia || (ofME == null && ofVS == null))
            {
                res.Tag = "Descanso";
                res.StatusResumen = "Descanso";
                res.EstadoEntrada = EstadoCampoAsistencia.Descanso;
                res.EstadoInicioDescanso = EstadoCampoAsistencia.Descanso;
                res.EstadoFinDescanso = EstadoCampoAsistencia.Descanso;
                res.EstadoSalida = EstadoCampoAsistencia.Descanso;
                return res;
            }

            var estados = new List<string>();
            var tTol = TimeSpan.FromMinutes(tolerancia);

            // ME (Entrada)
            if (TryParseHora(reg.Entrada, out var me) && ofME.HasValue)
            {
                if (me > ofME.Value + tTol)
                {
                    res.EstadoEntrada = EstadoCampoAsistencia.Retardo;
                    estados.Add("Retardo");
                }
            }
            else if (ofME.HasValue)
            {
                res.EstadoEntrada = EstadoCampoAsistencia.Faltante;
                estados.Add("Falta");
            }

            if (!esCorrida)
            {
                // MS (Inicio descanso)
                if (TryParseHora(reg.InicioDescanso, out var ms) && ofMS.HasValue)
                {
                    if (ms < ofMS.Value)
                    {
                        res.EstadoInicioDescanso = EstadoCampoAsistencia.Anticipado;
                        estados.Add("Salida Anticipada");
                    }
                }

                // VE (Fin descanso)
                if (TryParseHora(reg.FinDescanso, out var ve) && ofVE.HasValue)
                {
                    if (ve > ofVE.Value + tTol)
                    {
                        res.EstadoFinDescanso = EstadoCampoAsistencia.Retardo;
                        estados.Add("Retardo");
                    }
                }
            }

            // VS (Salida)
            if (TryParseHora(reg.Salida, out var vs) && ofVS.HasValue)
            {
                if (vs < ofVS.Value)
                {
                    res.EstadoSalida = EstadoCampoAsistencia.Anticipado;
                    estados.Add("Salida Anticipada");
                }
            }
            else if (ofVS.HasValue)
            {
                res.EstadoSalida = EstadoCampoAsistencia.Faltante;
                estados.Add("Falta");
            }

            res.StatusResumen = estados.Count == 0
                ? "OK"
                : string.Join(" / ", estados.Distinct());

            return res;
        }

        public static List<EvaluacionAsistenciaFila> ConstruirEvaluacionesConHuecos(
            List<RegistroAsistencia> registrosReales,
            List<EmpleadoTenantModel> empleados,
            ConfiguracionAsistenciaTenant config,
            DateTime? desde,
            DateTime? hasta)
        {
            var mapaEmpleados = empleados
                .Where(e => !string.IsNullOrWhiteSpace(e.Numero))
                .GroupBy(e => e.Numero.Trim(), StringComparer.OrdinalIgnoreCase)
                .ToDictionary(g => g.Key, g => g.First(), StringComparer.OrdinalIgnoreCase);

            var resultados = new List<EvaluacionAsistenciaFila>();

            foreach (var reg in registrosReales)
            {
                mapaEmpleados.TryGetValue((reg.EmpleadoId ?? "").Trim(), out var emp);
                resultados.Add(EvaluarRegistro(reg, emp, config));
            }

            if (config == null || (!config.GenerarDescansosEnMemoria && !config.DetectarFaltasPorBrincoDia))
                return resultados;

            var fechasReales = registrosReales
                .Select(r => TryParseFecha(r.Fecha, out var f) ? (DateTime?)f.Date : null)
                .Where(f => f.HasValue)
                .Select(f => f!.Value)
                .ToList();

            if (fechasReales.Count == 0)
                return resultados;

            DateTime minFecha = (desde?.Date ?? fechasReales.Min());
            DateTime maxFecha = (hasta?.Date ?? fechasReales.Max());
            if (maxFecha < minFecha) return resultados;

            var existentesSet = new HashSet<string>(
                registrosReales.Select(r => $"{(r.EmpleadoId ?? "").Trim().ToLower()}|{(r.Fecha ?? "").Trim()}"),
                StringComparer.OrdinalIgnoreCase);

            foreach (var emp in empleados)
            {
                string empId = (emp.Numero ?? "").Trim();
                if (string.IsNullOrWhiteSpace(empId)) continue;

                for (var d = minFecha; d <= maxFecha; d = d.AddDays(1))
                {
                    string fechaStr = d.ToString("yyyy-MM-dd");
                    if (existentesSet.Contains($"{empId.ToLower()}|{fechaStr}"))
                        continue;

                    var (ofME, _, _, ofVS, tieneHorarioDia) = ObtenerHorarioOficialDia(emp, d.DayOfWeek);
                    string jornada = string.IsNullOrWhiteSpace(emp.TipoJornada) ? "Completa" : emp.TipoJornada.Trim();

                    if (!tieneHorarioDia || (ofME == null && ofVS == null))
                    {
                        if (!config.GenerarDescansosEnMemoria) continue;

                        resultados.Add(new EvaluacionAsistenciaFila
                        {
                            EsSintetico = true,
                            Tag = "Descanso",
                            StatusResumen = "Descanso",
                            EstadoEntrada = EstadoCampoAsistencia.Descanso,
                            EstadoInicioDescanso = EstadoCampoAsistencia.Descanso,
                            EstadoFinDescanso = EstadoCampoAsistencia.Descanso,
                            EstadoSalida = EstadoCampoAsistencia.Descanso,
                            Registro = new RegistroAsistencia
                            {
                                EmpleadoId = empId,
                                Nombre = emp.Nombre,
                                Puesto = emp.Puesto,
                                Sucursal = emp.Sucursal,
                                TipoJornada = jornada,
                                Fecha = fechaStr,
                                DeviceId = "DESCANSOS",
                                Entrada = "Descanso",
                                InicioDescanso = "--:--:--",
                                FinDescanso = "--:--:--",
                                Salida = "Descanso"
                            }
                        });
                    }
                    else if (config.DetectarFaltasPorBrincoDia)
                    {
                        resultados.Add(new EvaluacionAsistenciaFila
                        {
                            EsSintetico = true,
                            Tag = "Falta",
                            StatusResumen = "Falta",
                            EstadoEntrada = EstadoCampoAsistencia.Faltante,
                            EstadoInicioDescanso = EstadoCampoAsistencia.Faltante,
                            EstadoFinDescanso = EstadoCampoAsistencia.Faltante,
                            EstadoSalida = EstadoCampoAsistencia.Faltante,
                            Registro = new RegistroAsistencia
                            {
                                EmpleadoId = empId,
                                Nombre = emp.Nombre,
                                Puesto = emp.Puesto,
                                Sucursal = emp.Sucursal,
                                TipoJornada = jornada,
                                Fecha = fechaStr,
                                DeviceId = "SIN MARCAJE",
                                Entrada = "",
                                InicioDescanso = "",
                                FinDescanso = "",
                                Salida = ""
                            }
                        });
                    }
                }
            }

            return resultados;
        }

        private static (TimeSpan? ME, TimeSpan? MS, TimeSpan? VE, TimeSpan? VS, bool TieneHorario)
            ObtenerHorarioOficialDia(EmpleadoTenantModel emp, DayOfWeek dia)
        {
            string meStr, msStr, veStr, vsStr, flagDia;

            switch (dia)
            {
                case DayOfWeek.Monday:
                    meStr = emp.LunesME; msStr = emp.LunesMS; veStr = emp.LunesVE; vsStr = emp.LunesVS; flagDia = emp.DiaLunes;
                    break;
                case DayOfWeek.Tuesday:
                    meStr = emp.MartesME; msStr = emp.MartesMS; veStr = emp.MartesVE; vsStr = emp.MartesVS; flagDia = emp.DiaMartes;
                    break;
                case DayOfWeek.Wednesday:
                    meStr = emp.MiercolesME; msStr = emp.MiercolesMS; veStr = emp.MiercolesVE; vsStr = emp.MiercolesVS; flagDia = emp.DiaMiercoles;
                    break;
                case DayOfWeek.Thursday:
                    meStr = emp.JuevesME; msStr = emp.JuevesMS; veStr = emp.JuevesVE; vsStr = emp.JuevesVS; flagDia = emp.DiaJueves;
                    break;
                case DayOfWeek.Friday:
                    meStr = emp.ViernesME; msStr = emp.ViernesMS; veStr = emp.ViernesVE; vsStr = emp.ViernesVS; flagDia = emp.DiaViernes;
                    break;
                case DayOfWeek.Saturday:
                    meStr = emp.SabadoME; msStr = emp.SabadoMS; veStr = emp.SabadoVE; vsStr = emp.SabadoVS; flagDia = emp.DiaSabado;
                    break;
                default:
                    meStr = emp.DomingoME; msStr = emp.DomingoMS; veStr = emp.DomingoVE; vsStr = emp.DomingoVS; flagDia = emp.DiaDomingo;
                    break;
            }

            bool tiene = TryParseHora(meStr, out var me) || TryParseHora(vsStr, out var vs);
            if (!string.IsNullOrWhiteSpace(flagDia) &&
                (flagDia.Trim().Equals("no", StringComparison.OrdinalIgnoreCase) ||
                 flagDia.Trim().Equals("descanso", StringComparison.OrdinalIgnoreCase) ||
                 flagDia.Trim().Equals("0", StringComparison.OrdinalIgnoreCase)))
            {
                tiene = false;
            }

            TryParseHora(msStr, out var ms);
            TryParseHora(veStr, out var ve);

            return (
                TryParseHora(meStr, out me) ? me : null,
                TryParseHora(msStr, out ms) ? ms : null,
                TryParseHora(veStr, out ve) ? ve : null,
                TryParseHora(vsStr, out vs) ? vs : null,
                tiene
            );
        }

        private static bool TryParseFecha(string? texto, out DateTime fecha)
        {
            fecha = default;
            if (string.IsNullOrWhiteSpace(texto)) return false;
            string[] formatos = { "yyyy-MM-dd", "dd/MM/yyyy", "yyyy/MM/dd" };
            return DateTime.TryParseExact(texto.Trim(), formatos, CultureInfo.InvariantCulture, DateTimeStyles.None, out fecha)
                || DateTime.TryParse(texto.Trim(), CultureInfo.InvariantCulture, DateTimeStyles.None, out fecha);
        }

        private static bool TryParseHora(string? texto, out TimeSpan hora)
        {
            hora = default;
            if (string.IsNullOrWhiteSpace(texto)) return false;
            string[] formatos = { @"hh\:mm\:ss", @"h\:mm\:ss", @"hh\:mm", @"h\:mm" };
            return TimeSpan.TryParseExact(texto.Trim(), formatos, CultureInfo.InvariantCulture, out hora)
                || TimeSpan.TryParse(texto.Trim(), CultureInfo.InvariantCulture, out hora);
        }
    }
}