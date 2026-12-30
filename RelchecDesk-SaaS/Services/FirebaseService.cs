using ClosedXML.Excel;
using Google.Apis.Auth.OAuth2;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using RelchecDesk_SaaS.Models;
using System.IO.Compression;
using System.Net.Http.Headers;
using System.Net.Http.Json;

namespace RelchecDesk_SaaS.Services
{
    public class ResultadoLoginModel
    {
        public bool CredencialesValidas { get; set; }
        public bool Activa { get; set; }
        public string FechaFinLicencia { get; set; }
    }

    public class DispositivoFirebaseModel
    {
        [JsonProperty("alias")]
        public string Alias { get; set; } = "";

        [JsonProperty("autorizado")]
        public bool Autorizado { get; set; }

        [JsonProperty("fechafinlicencia")]
        public string FechaFinLicencia { get; set; } = "";

        [JsonProperty("fechainstalacion")]
        public string FechaInstalacion { get; set; } = "";

        [JsonProperty("marca")]
        public string Marca { get; set; } = "";

        [JsonProperty("modelo")]
        public string Modelo { get; set; } = "";

        [JsonProperty("checkin_records")]
        public object CheckinRecords { get; set; }

        [JsonProperty("employees")]
        public object Employees { get; set; }
    }

    public class SupabaseStorageItem
    {
        [JsonProperty("name")]
        public string Name { get; set; } = "";

        [JsonProperty("id")]
        public string Id { get; set; } = "";

        [JsonProperty("metadata")]
        public object Metadata { get; set; }
    }

    public class FirebaseService
    {
        private readonly HttpClient _httpClient;
        private readonly string _firebaseBaseUrl = "https://relchec-default-rtdb.firebaseio.com";
        //private readonly string _serviceAccountPath = Path.Combine(AppContext.BaseDirectory, "Services", "service-account.json"); para lleer de render
        private readonly string _serviceAccountPath = File.Exists("/etc/secrets/service-account.json")
    ? "/etc/secrets/service-account.json"
    : Path.Combine(AppContext.BaseDirectory, "Services", "service-account.json");
        // Configuración de Supabase
        private readonly string _supabaseProjectId = "sjlaekoixmuiagrxtodv";
        private readonly string _supabaseBucket = "RelChec";

        // SERVICE ROLE KEY SECRETA DE SUPABASE:
        private readonly string _supabaseApiKey = "eyJhbGciOiJIUzI1NiIsInR5cCI6IkpXVCJ9.eyJpc3MiOiJzdXBhYmFzZSIsInJlZiI6InNqbGFla29peG11aWFncnh0b2R2Iiwicm9sZSI6ImFub24iLCJpYXQiOjE3NzQ1Mzk4NDAsImV4cCI6MjA5MDExNTg0MH0.iaJQLPBJeWILYGl1rTmaItQsagQvBSqpMmqtXVnwDWY";

        public FirebaseService(HttpClient httpClient)
        {
            _httpClient = httpClient;
        }

        private async Task<string> ObtenerTokenAccesoAsync()
        {
            try
            {
                if (!File.Exists(_serviceAccountPath)) return null;

                GoogleCredential credential = GoogleCredential.FromFile(_serviceAccountPath)
                    .CreateScoped(
                        "https://www.googleapis.com/auth/firebase.database",
                        "https://www.googleapis.com/auth/userinfo.email"
                    );

                var token = await credential.UnderlyingCredential.GetAccessTokenForRequestAsync();
                return token;
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Error crítico al autenticar con Cuenta de Servicio: {ex.Message}");
                return null;
            }
        }

        public async Task<ConfiguracionAsistenciaTenant> ObtenerConfiguracionAsistenciaAsync(string tenantId)
        {
            var defecto = new ConfiguracionAsistenciaTenant();
            try
            {
                string tenantKey = tenantId?.Trim().ToLower() ?? "";
                if (string.IsNullOrWhiteSpace(tenantKey)) return defecto;

                var token = await ObtenerTokenAccesoAsync();
                var url = string.IsNullOrEmpty(token)
                    ? $"{_firebaseBaseUrl}/tenants/{tenantKey}/config/asistencia_reglas.json"
                    : $"{_firebaseBaseUrl}/tenants/{tenantKey}/config/asistencia_reglas.json?access_token={token}";

                var response = await _httpClient.GetAsync(url);
                if (!response.IsSuccessStatusCode) return defecto;

                var json = await response.Content.ReadAsStringAsync();
                if (string.IsNullOrWhiteSpace(json) || json == "null") return defecto;

                return JsonConvert.DeserializeObject<ConfiguracionAsistenciaTenant>(json) ?? defecto;
            }
            catch
            {
                return defecto;
            }
        }

        public async Task<bool> GuardarConfiguracionAsistenciaAsync(string tenantId, ConfiguracionAsistenciaTenant config)
        {
            try
            {
                string tenantKey = tenantId?.Trim().ToLower() ?? "";
                if (string.IsNullOrWhiteSpace(tenantKey) || config == null) return false;

                config.ToleranciaRetardoMinutos = Math.Clamp(config.ToleranciaRetardoMinutos, 0, 240);
                config.ActualizadoEn = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss");

                var token = await ObtenerTokenAccesoAsync();
                var url = string.IsNullOrEmpty(token)
                    ? $"{_firebaseBaseUrl}/tenants/{tenantKey}/config/asistencia_reglas.json"
                    : $"{_firebaseBaseUrl}/tenants/{tenantKey}/config/asistencia_reglas.json?access_token={token}";

                var response = await _httpClient.PutAsJsonAsync(url, config);
                return response.IsSuccessStatusCode;
            }
            catch
            {
                return false;
            }
        }

        public async Task<Dictionary<string, EmpresaModel>> ObtenerDirectorioEmpresasAsync()
        {
            try
            {
                var token = await ObtenerTokenAccesoAsync();
                var url = string.IsNullOrEmpty(token)
                    ? $"{_firebaseBaseUrl}/companies_directory.json"
                    : $"{_firebaseBaseUrl}/companies_directory.json?access_token={token}";

                var response = await _httpClient.GetAsync(url);
                if (!response.IsSuccessStatusCode) return new Dictionary<string, EmpresaModel>();

                var jsonString = await response.Content.ReadAsStringAsync();
                if (string.IsNullOrEmpty(jsonString) || jsonString == "null") return new Dictionary<string, EmpresaModel>();

                return JsonConvert.DeserializeObject<Dictionary<string, EmpresaModel>>(jsonString) ?? new();
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Error al obtener directorio: {ex.Message}");
                return new Dictionary<string, EmpresaModel>();
            }
        }

        public async Task<List<RegistroAsistencia>> ObtenerAsistenciasPorTenantAsync(string tenantId)
        {
            var listaAsistencias = new List<RegistroAsistencia>();
            try
            {
                if (string.IsNullOrWhiteSpace(tenantId) || tenantId.Equals("MASTER", StringComparison.OrdinalIgnoreCase))
                {
                    return listaAsistencias;
                }

                string tenantKey = tenantId.Trim().ToLower();
                var token = await ObtenerTokenAccesoAsync();

                var url = string.IsNullOrEmpty(token)
                    ? $"{_firebaseBaseUrl}/companies/{tenantKey}.json"
                    : $"{_firebaseBaseUrl}/companies/{tenantKey}.json?access_token={token}";

                var response = await _httpClient.GetAsync(url);
                if (!response.IsSuccessStatusCode) return listaAsistencias;

                var jsonString = await response.Content.ReadAsStringAsync();
                if (string.IsNullOrEmpty(jsonString) || jsonString == "null") return listaAsistencias;

                var empresaData = JsonConvert.DeserializeObject<Dictionary<string, object>>(jsonString);
                if (empresaData == null || !empresaData.ContainsKey("devices")) return listaAsistencias;

                var devicesToken = JToken.FromObject(empresaData["devices"]);

                if (devicesToken is JObject devicesObj)
                {
                    foreach (var deviceProp in devicesObj.Properties())
                    {
                        string deviceId = deviceProp.Name;
                        var deviceObj = deviceProp.Value;

                        string aliasDispositivo = deviceObj["alias"]?.ToString();
                        if (string.IsNullOrEmpty(aliasDispositivo)) aliasDispositivo = deviceId;

                        var checkinsToken = deviceObj["checkin_records"];
                        if (checkinsToken != null && checkinsToken is JObject checkinsObj)
                        {
                            foreach (var empProp in checkinsObj.Properties())
                            {
                                string empleadoId = empProp.Name;
                                var fechasToken = empProp.Value;

                                if (fechasToken != null && fechasToken is JObject fechasObj)
                                {
                                    foreach (var fechaProp in fechasObj.Properties())
                                    {
                                        string fecha = fechaProp.Name;
                                        var datosRegistro = fechaProp.Value;

                                        var registro = new RegistroAsistencia
                                        {
                                            TenantId = tenantKey,
                                            DeviceId = aliasDispositivo,
                                            EmpleadoId = empleadoId,
                                            Fecha = fecha,
                                            Nombre = datosRegistro?["nombre"]?.ToString() ?? "",
                                            Puesto = datosRegistro?["puesto"]?.ToString() ?? "",
                                            Sucursal = datosRegistro?["sucursal"]?.ToString() ?? "",
                                            TipoJornada = datosRegistro?["TipoJornada"]?.ToString() ??
                                              datosRegistro?["tipoJornada"]?.ToString() ??
                                              datosRegistro?["TIPOJORNADA"]?.ToString() ?? "Completa",
                                            Entrada = datosRegistro?["entrada"]?.ToString() ?? "",
                                            Salida = datosRegistro?["salida"]?.ToString() ?? "",
                                            InicioDescanso = datosRegistro?["inicioDescanso"]?.ToString() ?? "",
                                            FinDescanso = datosRegistro?["finDescanso"]?.ToString() ?? "",
                                            FotoPath = datosRegistro?["fotoPath"]?.ToString() ?? ""
                                        };

                                        registro.FotoUrl = $"https://{_supabaseProjectId}.supabase.co/storage/v1/object/public/{_supabaseBucket}/companies/{tenantKey}/{deviceId}/{empleadoId}/{fecha}/{registro.FotoPath}";
                                        listaAsistencias.Add(registro);
                                    }
                                }
                            }
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Error al procesar asistencias de {tenantId}: {ex.Message}");
            }

            return listaAsistencias;
        }

        public async Task<bool> ActualizarHorariosAsistenciaAsync(string tenantId, string deviceIdOriginal, string empleadoId, string fecha, string entrada, string inicioDescanso, string finDescanso, string salida)
        {
            try
            {
                string tenantKey = tenantId?.Trim().ToLower() ?? "";
                string empKey = empleadoId?.Trim() ?? "";
                string fechaKey = fecha?.Trim() ?? "";

                if (string.IsNullOrEmpty(tenantKey) || string.IsNullOrEmpty(deviceIdOriginal) || string.IsNullOrEmpty(empKey) || string.IsNullOrEmpty(fechaKey))
                    return false;

                var dispositivos = await ObtenerDispositivosDirectosAsync(tenantKey);
                string realDeviceId = deviceIdOriginal;

                if (dispositivos != null)
                {
                    foreach (var dev in dispositivos)
                    {
                        if (dev.Key.Equals(deviceIdOriginal, StringComparison.OrdinalIgnoreCase) ||
                            (dev.Value.Alias != null && dev.Value.Alias.Equals(deviceIdOriginal, StringComparison.OrdinalIgnoreCase)))
                        {
                            realDeviceId = dev.Key;
                            break;
                        }
                    }
                }

                var token = await ObtenerTokenAccesoAsync();

                var url = string.IsNullOrEmpty(token)
                    ? $"{_firebaseBaseUrl}/companies/{tenantKey}/devices/{realDeviceId}/checkin_records/{empKey}/{fechaKey}.json"
                    : $"{_firebaseBaseUrl}/companies/{tenantKey}/devices/{realDeviceId}/checkin_records/{empKey}/{fechaKey}.json?access_token={token}";

                var payload = new Dictionary<string, object>
                {
                    { "entrada", entrada ?? "" },
                    { "inicioDescanso", inicioDescanso ?? "" },
                    { "finDescanso", finDescanso ?? "" },
                    { "salida", salida ?? "" }
                };

                string jsonPayload = JsonConvert.SerializeObject(payload);
                var content = new StringContent(jsonPayload, System.Text.Encoding.UTF8, "application/json");

                var request = new HttpRequestMessage(new HttpMethod("PATCH"), url) { Content = content };
                var response = await _httpClient.SendAsync(request);

                return response.IsSuccessStatusCode;
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Excepción al actualizar horarios: {ex.Message}");
                return false;
            }
        }

        public async Task<List<EmpleadoTenantModel>> ObtenerEmpleadosPorTenantAsync(string tenantId)
        {
            var resultado = new List<EmpleadoTenantModel>();
            try
            {
                string tenantKey = tenantId?.Trim().ToLower() ?? "";
                if (string.IsNullOrWhiteSpace(tenantKey) || tenantKey.Equals("master", StringComparison.OrdinalIgnoreCase))
                    return resultado;

                var token = await ObtenerTokenAccesoAsync();
                var urlCatalogo = string.IsNullOrEmpty(token)
                    ? $"{_firebaseBaseUrl}/companies/{tenantKey}/employees.json"
                    : $"{_firebaseBaseUrl}/companies/{tenantKey}/employees.json?access_token={token}";

                var mapaEmpleados = new Dictionary<string, EmpleadoTenantModel>(StringComparer.OrdinalIgnoreCase);

                var respCatalogo = await _httpClient.GetAsync(urlCatalogo);
                if (respCatalogo.IsSuccessStatusCode)
                {
                    var jsonCatalogo = await respCatalogo.Content.ReadAsStringAsync();
                    if (!string.IsNullOrWhiteSpace(jsonCatalogo) && jsonCatalogo != "null")
                    {
                        var dict = JsonConvert.DeserializeObject<Dictionary<string, EmpleadoTenantModel>>(jsonCatalogo);
                        if (dict != null)
                        {
                            foreach (var kvp in dict)
                            {
                                var emp = kvp.Value ?? new EmpleadoTenantModel();
                                if (string.IsNullOrWhiteSpace(emp.Numero)) emp.Numero = kvp.Key.Trim();
                                if (string.IsNullOrWhiteSpace(emp.TipoJornada)) emp.TipoJornada = "Completa";
                                mapaEmpleados[emp.Numero.Trim()] = emp;
                            }
                        }
                    }
                }

                var dispositivos = await ObtenerDispositivosDirectosAsync(tenantKey);
                if (dispositivos != null)
                {
                    foreach (var dev in dispositivos)
                    {
                        if (dev.Value?.Employees == null) continue;
                        var empJObj = JObject.FromObject(dev.Value.Employees);
                        foreach (var prop in empJObj.Properties())
                        {
                            string numero = prop.Name.Trim();
                            if (string.IsNullOrWhiteSpace(numero)) continue;

                            var obj = prop.Value as JObject;
                            string nombre = obj?["nombre"]?.ToString() ?? obj?["Nombre"]?.ToString() ?? "";
                            string puesto = obj?["puesto"]?.ToString() ?? obj?["Puesto"]?.ToString() ?? "";
                            string sucursal = obj?["sucursal"]?.ToString() ?? obj?["Sucursal"]?.ToString() ?? "";
                            string jornada = obj?["tipoJornada"]?.ToString() ?? obj?["TipoJornada"]?.ToString() ?? "Completa";

                            if (!mapaEmpleados.TryGetValue(numero, out var existente))
                            {
                                mapaEmpleados[numero] = new EmpleadoTenantModel
                                {
                                    Numero = numero,
                                    Nombre = nombre,
                                    Puesto = puesto,
                                    Sucursal = sucursal,
                                    TipoJornada = string.IsNullOrWhiteSpace(jornada) ? "Completa" : jornada,
                                    OrigenAlta = "android",
                                    VieneDeDispositivo = true
                                };
                            }
                            else
                            {
                                if (string.IsNullOrWhiteSpace(existente.Nombre)) existente.Nombre = nombre;
                                if (string.IsNullOrWhiteSpace(existente.Puesto)) existente.Puesto = puesto;
                                if (string.IsNullOrWhiteSpace(existente.Sucursal)) existente.Sucursal = sucursal;
                                existente.VieneDeDispositivo = true;
                            }
                        }
                    }
                }

                resultado = mapaEmpleados.Values
                    .OrderBy(e => e.Numero, StringComparer.OrdinalIgnoreCase)
                    .ToList();
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Error al obtener empleados de {tenantId}: {ex.Message}");
            }

            return resultado;
        }

        public async Task<(bool Exito, int Creados, int Actualizados, string Error)> UpsertEmpleadosCsvAsync(
            string tenantId,
            List<EmpleadoTenantModel> empleados)
        {
            int creados = 0;
            int actualizados = 0;
            try
            {
                string tenantKey = tenantId?.Trim().ToLower() ?? "";
                if (string.IsNullOrWhiteSpace(tenantKey))
                    return (false, 0, 0, "Tenant inválido.");

                var existentes = (await ObtenerEmpleadosPorTenantAsync(tenantKey))
                    .ToDictionary(e => e.Numero.Trim(), StringComparer.OrdinalIgnoreCase);

                var token = await ObtenerTokenAccesoAsync();

                foreach (var emp in empleados)
                {
                    string numKey = emp.Numero?.Trim() ?? "";
                    if (string.IsNullOrWhiteSpace(numKey)) continue;

                    bool yaExiste = existentes.ContainsKey(numKey);

                    var payload = new Dictionary<string, object>
                    {
                        ["numero"] = numKey,
                        ["nombre"] = emp.Nombre?.Trim() ?? "",
                        ["puesto"] = emp.Puesto?.Trim() ?? "",
                        ["sucursal"] = emp.Sucursal?.Trim() ?? "",
                        ["tipoJornada"] = string.IsNullOrWhiteSpace(emp.TipoJornada) ? "Completa" : emp.TipoJornada.Trim(),
                        ["turno"] = emp.Turno?.Trim() ?? "",
                        ["lunesME"] = emp.LunesME?.Trim() ?? "",
                        ["lunesMS"] = emp.LunesMS?.Trim() ?? "",
                        ["lunesVE"] = emp.LunesVE?.Trim() ?? "",
                        ["lunesVS"] = emp.LunesVS?.Trim() ?? "",
                        ["martesME"] = emp.MartesME?.Trim() ?? "",
                        ["martesMS"] = emp.MartesMS?.Trim() ?? "",
                        ["martesVE"] = emp.MartesVE?.Trim() ?? "",
                        ["martesVS"] = emp.MartesVS?.Trim() ?? "",
                        ["miercolesME"] = emp.MiercolesME?.Trim() ?? "",
                        ["miercolesMS"] = emp.MiercolesMS?.Trim() ?? "",
                        ["miercolesVE"] = emp.MiercolesVE?.Trim() ?? "",
                        ["miercolesVS"] = emp.MiercolesVS?.Trim() ?? "",
                        ["juevesME"] = emp.JuevesME?.Trim() ?? "",
                        ["juevesMS"] = emp.JuevesMS?.Trim() ?? "",
                        ["juevesVE"] = emp.JuevesVE?.Trim() ?? "",
                        ["juevesVS"] = emp.JuevesVS?.Trim() ?? "",
                        ["viernesME"] = emp.ViernesME?.Trim() ?? "",
                        ["viernesMS"] = emp.ViernesMS?.Trim() ?? "",
                        ["viernesVE"] = emp.ViernesVE?.Trim() ?? "",
                        ["viernesVS"] = emp.ViernesVS?.Trim() ?? "",
                        ["sabadoME"] = emp.SabadoME?.Trim() ?? "",
                        ["sabadoMS"] = emp.SabadoMS?.Trim() ?? "",
                        ["sabadoVE"] = emp.SabadoVE?.Trim() ?? "",
                        ["sabadoVS"] = emp.SabadoVS?.Trim() ?? "",
                        ["domingoME"] = emp.DomingoME?.Trim() ?? "",
                        ["domingoMS"] = emp.DomingoMS?.Trim() ?? "",
                        ["domingoVE"] = emp.DomingoVE?.Trim() ?? "",
                        ["domingoVS"] = emp.DomingoVS?.Trim() ?? "",
                        ["asistencias"] = emp.Asistencias?.Trim() ?? "",
                        ["horasTotales"] = emp.HorasTotales?.Trim() ?? "",
                        ["diaLunes"] = emp.DiaLunes?.Trim() ?? "",
                        ["diaMartes"] = emp.DiaMartes?.Trim() ?? "",
                        ["diaMiercoles"] = emp.DiaMiercoles?.Trim() ?? "",
                        ["diaJueves"] = emp.DiaJueves?.Trim() ?? "",
                        ["diaViernes"] = emp.DiaViernes?.Trim() ?? "",
                        ["diaSabado"] = emp.DiaSabado?.Trim() ?? "",
                        ["diaDomingo"] = emp.DiaDomingo?.Trim() ?? ""
                    };

                    if (!yaExiste)
                    {
                        payload["origenAlta"] = string.IsNullOrWhiteSpace(emp.OrigenAlta) ? "csv" : emp.OrigenAlta;
                    }

                    var url = string.IsNullOrEmpty(token)
                        ? $"{_firebaseBaseUrl}/companies/{tenantKey}/employees/{Uri.EscapeDataString(numKey)}.json"
                        : $"{_firebaseBaseUrl}/companies/{tenantKey}/employees/{Uri.EscapeDataString(numKey)}.json?access_token={token}";

                    var content = new StringContent(JsonConvert.SerializeObject(payload), System.Text.Encoding.UTF8, "application/json");
                    var request = new HttpRequestMessage(new HttpMethod("PATCH"), url) { Content = content };
                    var response = await _httpClient.SendAsync(request);

                    if (!response.IsSuccessStatusCode)
                        return (false, creados, actualizados, $"Error al guardar empleado {numKey} (HTTP {(int)response.StatusCode}).");

                    if (yaExiste) actualizados++; else creados++;
                }

                return (true, creados, actualizados, "");
            }
            catch (Exception ex)
            {
                return (false, creados, actualizados, ex.Message);
            }
        }

        public async Task<bool> GuardarEmpleadoTenantAsync(string tenantId, EmpleadoTenantModel empleado)
        {
            var res = await UpsertEmpleadosCsvAsync(tenantId, new List<EmpleadoTenantModel> { empleado });
            return res.Exito;
        }

        public async Task<(bool Exito, string Error)> EnviarComandoBajaEmpleadoDispositivoAsync(
            string tenantId,
            string deviceIdOriginal,
            string numeroEmpleado)
        {
            try
            {
                string tenantKey = tenantId?.Trim().ToLower() ?? "";
                string numKey = numeroEmpleado?.Trim() ?? "";
                if (string.IsNullOrWhiteSpace(tenantKey) || string.IsNullOrWhiteSpace(deviceIdOriginal) || string.IsNullOrWhiteSpace(numKey))
                    return (false, "Empresa, dispositivo o número de empleado inválido.");

                var dispositivos = await ObtenerDispositivosDirectosAsync(tenantKey);
                string realDeviceId = deviceIdOriginal.Trim();

                if (dispositivos != null)
                {
                    foreach (var dev in dispositivos)
                    {
                        if (dev.Key.Equals(deviceIdOriginal, StringComparison.OrdinalIgnoreCase) ||
                            (dev.Value.Alias != null && dev.Value.Alias.Equals(deviceIdOriginal, StringComparison.OrdinalIgnoreCase)))
                        {
                            realDeviceId = dev.Key;
                            break;
                        }
                    }
                }

                var token = await ObtenerTokenAccesoAsync();

                var urlEmpDev = string.IsNullOrEmpty(token)
                    ? $"{_firebaseBaseUrl}/companies/{tenantKey}/devices/{realDeviceId}/employees/{Uri.EscapeDataString(numKey)}.json"
                    : $"{_firebaseBaseUrl}/companies/{tenantKey}/devices/{realDeviceId}/employees/{Uri.EscapeDataString(numKey)}.json?access_token={token}";
                await _httpClient.DeleteAsync(urlEmpDev);

                var urlCmd = string.IsNullOrEmpty(token)
                    ? $"{_firebaseBaseUrl}/companies/{tenantKey}/devices/{realDeviceId}/command.json"
                    : $"{_firebaseBaseUrl}/companies/{tenantKey}/devices/{realDeviceId}/command.json?access_token={token}";

                var payload = new
                {
                    action = "delete_employee_csv",
                    targetFile = "empleados.csv",
                    numero = numKey,
                    timestamp = DateTimeOffset.UtcNow.ToUnixTimeSeconds()
                };

                var response = await _httpClient.PutAsJsonAsync(urlCmd, payload);
                if (!response.IsSuccessStatusCode)
                    return (false, $"Firebase respondió HTTP {(int)response.StatusCode} al enviar comando.");

                return (true, "");
            }
            catch (Exception ex)
            {
                return (false, ex.Message);
            }
        }

        public async Task<(bool Exito, string Error)> EliminarEmpleadoTenantAsync(
            string tenantId,
            string numeroEmpleado,
            string? deviceIdDestino = null)
        {
            try
            {
                string tenantKey = tenantId?.Trim().ToLower() ?? "";
                string numKey = numeroEmpleado?.Trim() ?? "";
                if (string.IsNullOrWhiteSpace(tenantKey) || string.IsNullOrWhiteSpace(numKey))
                    return (false, "Empresa o número de empleado inválido.");

                var token = await ObtenerTokenAccesoAsync();
                var url = string.IsNullOrEmpty(token)
                    ? $"{_firebaseBaseUrl}/companies/{tenantKey}/employees/{Uri.EscapeDataString(numKey)}.json"
                    : $"{_firebaseBaseUrl}/companies/{tenantKey}/employees/{Uri.EscapeDataString(numKey)}.json?access_token={token}";

                var response = await _httpClient.DeleteAsync(url);
                if (!response.IsSuccessStatusCode)
                    return (false, $"Firebase respondió HTTP {(int)response.StatusCode}.");

                if (!string.IsNullOrWhiteSpace(deviceIdDestino))
                {
                    var cmdResult = await EnviarComandoBajaEmpleadoDispositivoAsync(tenantKey, deviceIdDestino, numKey);
                    if (!cmdResult.Exito)
                        return (true, $"Eliminado del catálogo, pero falló el comando al dispositivo: {cmdResult.Error}");
                }

                return (true, "");
            }
            catch (Exception ex)
            {
                return (false, ex.Message);
            }
        }

        public async Task<(bool Exito, string Error)> EliminarTodosEmpleadosTenantAsync(
            string tenantId,
            string? deviceIdDestino = null,
            IEnumerable<string>? numerosEmpleados = null)
        {
            try
            {
                string tenantKey = tenantId?.Trim().ToLower() ?? "";
                if (string.IsNullOrWhiteSpace(tenantKey))
                    return (false, "Empresa inválida.");

                var token = await ObtenerTokenAccesoAsync();
                var urlCatalogo = string.IsNullOrEmpty(token)
                    ? $"{_firebaseBaseUrl}/companies/{tenantKey}/employees.json"
                    : $"{_firebaseBaseUrl}/companies/{tenantKey}/employees.json?access_token={token}";

                var response = await _httpClient.DeleteAsync(urlCatalogo);
                if (!response.IsSuccessStatusCode)
                    return (false, $"Firebase respondió HTTP {(int)response.StatusCode} al limpiar el catálogo.");

                if (!string.IsNullOrWhiteSpace(deviceIdDestino))
                {
                    var dispositivos = await ObtenerDispositivosDirectosAsync(tenantKey);
                    string realDeviceId = deviceIdDestino.Trim();

                    if (dispositivos != null)
                    {
                        foreach (var dev in dispositivos)
                        {
                            if (dev.Key.Equals(deviceIdDestino, StringComparison.OrdinalIgnoreCase) ||
                                (dev.Value.Alias != null && dev.Value.Alias.Equals(deviceIdDestino, StringComparison.OrdinalIgnoreCase)))
                            {
                                realDeviceId = dev.Key;
                                break;
                            }
                        }
                    }

                    var urlEmpDevRoot = string.IsNullOrEmpty(token)
                        ? $"{_firebaseBaseUrl}/companies/{tenantKey}/devices/{realDeviceId}/employees.json"
                        : $"{_firebaseBaseUrl}/companies/{tenantKey}/devices/{realDeviceId}/employees.json?access_token={token}";
                    await _httpClient.DeleteAsync(urlEmpDevRoot);

                    var numeros = (numerosEmpleados ?? Enumerable.Empty<string>())
                        .Where(n => !string.IsNullOrWhiteSpace(n))
                        .Select(n => n.Trim())
                        .Distinct(StringComparer.OrdinalIgnoreCase)
                        .ToList();

                    var urlCmd = string.IsNullOrEmpty(token)
                        ? $"{_firebaseBaseUrl}/companies/{tenantKey}/devices/{realDeviceId}/command.json"
                        : $"{_firebaseBaseUrl}/companies/{tenantKey}/devices/{realDeviceId}/command.json?access_token={token}";

                    var payload = new
                    {
                        action = "delete_all_employees_csv",
                        targetFile = "empleados.csv",
                        numeros = numeros,
                        timestamp = DateTimeOffset.UtcNow.ToUnixTimeSeconds()
                    };

                    var cmdResponse = await _httpClient.PutAsJsonAsync(urlCmd, payload);
                    if (!cmdResponse.IsSuccessStatusCode)
                        return (true, $"Catálogo eliminado, pero falló el comando al dispositivo (HTTP {(int)cmdResponse.StatusCode}).");
                }

                return (true, "");
            }
            catch (Exception ex)
            {
                return (false, ex.Message);
            }
        }

        public async Task<(bool Exito, int Enviados, string Error)> EnviarCatalogoEmpleadosDispositivoAsync(
            string tenantId,
            string deviceId,
            List<EmpleadoTenantModel> empleados)
        {
            try
            {
                string tenantKey = tenantId?.Trim().ToLower() ?? "";
                if (string.IsNullOrWhiteSpace(tenantKey) || string.IsNullOrWhiteSpace(deviceId))
                    return (false, 0, "Empresa o dispositivo inválido.");

                var dispositivos = await ObtenerDispositivosDirectosAsync(tenantKey);
                string realDeviceId = deviceId.Trim();
                if (dispositivos != null)
                {
                    foreach (var dev in dispositivos)
                    {
                        if (dev.Key.Equals(deviceId, StringComparison.OrdinalIgnoreCase) ||
                            (dev.Value.Alias != null && dev.Value.Alias.Equals(deviceId, StringComparison.OrdinalIgnoreCase)))
                        {
                            realDeviceId = dev.Key;
                            break;
                        }
                    }
                }

                var empleadosBase = empleados
                    .Where(e => !string.IsNullOrWhiteSpace(e.Numero))
                    .Select(e => new Dictionary<string, string>
                    {
                        ["Numero"] = e.Numero.Trim(),
                        ["Nombre"] = e.Nombre?.Trim() ?? "",
                        ["Puesto"] = e.Puesto?.Trim() ?? "",
                        ["Sucursal"] = e.Sucursal?.Trim() ?? "",
                        ["TipoJornada"] = string.IsNullOrWhiteSpace(e.TipoJornada) ? "Completa" : e.TipoJornada.Trim()
                    })
                    .ToList();

                var token = await ObtenerTokenAccesoAsync();
                var url = string.IsNullOrEmpty(token)
                    ? $"{_firebaseBaseUrl}/companies/{tenantKey}/devices/{realDeviceId}/command.json"
                    : $"{_firebaseBaseUrl}/companies/{tenantKey}/devices/{realDeviceId}/command.json?access_token={token}";

                var payload = new
                {
                    action = "sync_employees_csv",
                    targetFile = "empleados.csv",
                    mode = "create_or_update",
                    fields = new[] { "Numero", "Nombre", "Puesto", "Sucursal", "TipoJornada" },
                    employees = empleadosBase,
                    timestamp = DateTimeOffset.UtcNow.ToUnixTimeSeconds()
                };

                var response = await _httpClient.PutAsJsonAsync(url, payload);
                if (!response.IsSuccessStatusCode)
                    return (false, 0, $"Firebase respondió HTTP {(int)response.StatusCode}.");

                return (true, empleadosBase.Count, "");
            }
            catch (Exception ex)
            {
                return (false, 0, ex.Message);
            }
        }

        public async Task<ResultadoLoginModel> ValidarYObtenerDatosEmpresaAsync(string tenantId, string passwordIngresada)
        {
            var resultado = new ResultadoLoginModel { CredencialesValidas = false, Activa = false, FechaFinLicencia = "" };
            try
            {
                string tenantKey = tenantId?.Trim().ToLower() ?? "";
                if (string.IsNullOrEmpty(tenantKey)) return resultado;

                var token = await ObtenerTokenAccesoAsync();
                var url = string.IsNullOrEmpty(token)
                    ? $"{_firebaseBaseUrl}/companies_directory/{tenantKey}.json"
                    : $"{_firebaseBaseUrl}/companies_directory/{tenantKey}.json?access_token={token}";

                var response = await _httpClient.GetAsync(url);
                if (!response.IsSuccessStatusCode) return resultado;

                var jsonString = await response.Content.ReadAsStringAsync();
                if (string.IsNullOrEmpty(jsonString) || jsonString == "null") return resultado;

                var empresaObj = JObject.Parse(jsonString);
                if (empresaObj == null) return resultado;

                string codigoCorrecto = empresaObj["codigoActivacion"]?.ToString()?.Trim() ?? "";
                string passwordClean = passwordIngresada?.Trim() ?? "";
                if (string.IsNullOrEmpty(codigoCorrecto) || !passwordClean.Equals(codigoCorrecto, StringComparison.Ordinal))
                {
                    return resultado;
                }

                resultado.CredencialesValidas = true;

                var activaToken = empresaObj["activa"];
                bool estadoActiva = false;
                if (activaToken != null)
                {
                    try { estadoActiva = activaToken.Value<bool>(); }
                    catch { bool.TryParse(activaToken.ToString(), out estadoActiva); }
                }
                resultado.Activa = estadoActiva;

                resultado.FechaFinLicencia = empresaObj["fechaFinLicencia"]?.ToString()?.Trim() ?? "";
                return resultado;
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Error en validación profunda: {ex.Message}");
                return resultado;
            }
        }

        public async Task<bool> ValidarCredencialesSuperAdminAsync(string usuarioIngresado, string passwordIngresada)
        {
            try
            {
                var token = await ObtenerTokenAccesoAsync();

                var urlUser = string.IsNullOrEmpty(token)
                    ? $"{_firebaseBaseUrl}/config/superadmin_user_fordesk.json"
                    : $"{_firebaseBaseUrl}/config/superadmin_user_fordesk.json?access_token={token}";

                var urlPass = string.IsNullOrEmpty(token)
                    ? $"{_firebaseBaseUrl}/config/superadmin_password.json"
                    : $"{_firebaseBaseUrl}/config/superadmin_password.json?access_token={token}";

                var responseUser = await _httpClient.GetAsync(urlUser);
                var responsePass = await _httpClient.GetAsync(urlPass);

                if (!responseUser.IsSuccessStatusCode || !responsePass.IsSuccessStatusCode) return false;

                string rawUser = await responseUser.Content.ReadAsStringAsync();
                string rawPass = await responsePass.Content.ReadAsStringAsync();

                string usuarioCorrecto = rawUser?.Replace("\"", "")?.Trim() ?? "";
                string passwordCorrecta = rawPass?.Replace("\"", "")?.Trim() ?? "";

                return usuarioIngresado?.Trim() == usuarioCorrecto && passwordIngresada?.Trim() == passwordCorrecta;
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Error al validar Superadmin: {ex.Message}");
                return false;
            }
        }

        public async Task<bool> ActualizarCredencialesSuperAdminAsync(string nuevoUsuario, string nuevaPassword)
        {
            try
            {
                var token = await ObtenerTokenAccesoAsync();

                var urlUser = string.IsNullOrEmpty(token)
                    ? $"{_firebaseBaseUrl}/config/superadmin_user_fordesk.json"
                    : $"{_firebaseBaseUrl}/config/superadmin_user_fordesk.json?access_token={token}";

                var urlPass = string.IsNullOrEmpty(token)
                    ? $"{_firebaseBaseUrl}/config/superadmin_password.json"
                    : $"{_firebaseBaseUrl}/config/superadmin_password.json?access_token={token}";

                var resUser = await _httpClient.PutAsJsonAsync(urlUser, nuevoUsuario);
                var resPass = await _httpClient.PutAsJsonAsync(urlPass, nuevaPassword);

                return resUser.IsSuccessStatusCode && resPass.IsSuccessStatusCode;
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Error al actualizar credenciales de Superadmin: {ex.Message}");
                return false;
            }
        }

        public async Task<bool> GuardarEmpresaAsync(string tenantId, EmpresaModel empresa)
        {
            try
            {
                string tenantKey = tenantId?.Trim().ToLower() ?? "";
                if (string.IsNullOrEmpty(tenantKey)) return false;

                var token = await ObtenerTokenAccesoAsync();
                var url = string.IsNullOrEmpty(token)
                    ? $"{_firebaseBaseUrl}/companies_directory/{tenantKey}.json"
                    : $"{_firebaseBaseUrl}/companies_directory/{tenantKey}.json?access_token={token}";

                var response = await _httpClient.PutAsJsonAsync(url, empresa);
                return response.IsSuccessStatusCode;
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Error al guardar empresa: {ex.Message}");
                return false;
            }
        }

        public async Task<bool> EliminarEmpresaAsync(string tenantId)
        {
            try
            {
                string tenantKey = tenantId?.Trim().ToLower() ?? "";
                if (string.IsNullOrEmpty(tenantKey)) return false;

                var token = await ObtenerTokenAccesoAsync();
                var urlDir = string.IsNullOrEmpty(token)
                    ? $"{_firebaseBaseUrl}/companies_directory/{tenantKey}.json"
                    : $"{_firebaseBaseUrl}/companies_directory/{tenantKey}.json?access_token={token}";

                var resDir = await _httpClient.DeleteAsync(urlDir);

                var urlCompany = string.IsNullOrEmpty(token)
                    ? $"{_firebaseBaseUrl}/companies/{tenantKey}.json"
                    : $"{_firebaseBaseUrl}/companies/{tenantKey}.json?access_token={token}";

                await _httpClient.DeleteAsync(urlCompany);

                await EliminarCarpetaSupabaseAsync($"companies/{tenantKey}");

                return resDir.IsSuccessStatusCode;
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Error al eliminar empresa: {ex.Message}");
                return false;
            }
        }

        public async Task<Dictionary<string, DispositivoFirebaseModel>> ObtenerDispositivosDirectosAsync(string tenantId)
        {
            try
            {
                string tenantKey = tenantId?.Trim().ToLower() ?? "";
                if (string.IsNullOrEmpty(tenantKey)) return new();

                var token = await ObtenerTokenAccesoAsync();
                var url = string.IsNullOrEmpty(token)
                    ? $"{_firebaseBaseUrl}/companies/{tenantKey}/devices.json"
                    : $"{_firebaseBaseUrl}/companies/{tenantKey}/devices.json?access_token={token}";

                var response = await _httpClient.GetAsync(url);
                if (!response.IsSuccessStatusCode) return new();

                var jsonString = await response.Content.ReadAsStringAsync();
                if (string.IsNullOrEmpty(jsonString) || jsonString == "null") return new();

                return JsonConvert.DeserializeObject<Dictionary<string, DispositivoFirebaseModel>>(jsonString) ?? new();
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Error al obtener dispositivos: {ex.Message}");
                return new();
            }
        }

        public async Task<bool> ActualizarCamposDispositivoAsync(string tenantId, string deviceId, string alias, bool autorizado, string fechaFinLicencia, string fechaInstalacion, string marca, string modelo)
        {
            try
            {
                string tenantKey = tenantId?.Trim().ToLower() ?? "";
                if (string.IsNullOrEmpty(tenantKey) || string.IsNullOrEmpty(deviceId)) return false;

                var token = await ObtenerTokenAccesoAsync();
                var url = string.IsNullOrEmpty(token)
                    ? $"{_firebaseBaseUrl}/companies/{tenantKey}/devices/{deviceId}.json"
                    : $"{_firebaseBaseUrl}/companies/{tenantKey}/devices/{deviceId}.json?access_token={token}";

                var payload = new
                {
                    alias = alias,
                    autorizado = autorizado,
                    fechafinlicencia = fechaFinLicencia,
                    fechainstalacion = fechaInstalacion,
                    marca = marca,
                    modelo = modelo
                };

                var content = new StringContent(JsonConvert.SerializeObject(payload), System.Text.Encoding.UTF8, "application/json");
                var request = new HttpRequestMessage(new HttpMethod("PATCH"), url) { Content = content };

                var response = await _httpClient.SendAsync(request);
                return response.IsSuccessStatusCode;
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Error al actualizar campos del dispositivo: {ex.Message}");
                return false;
            }
        }

        public async Task<bool> EnviarComandoRemotoAsync(string tenantId, string deviceIdOriginal, string accion)
        {
            try
            {
                string tenantKey = tenantId?.Trim().ToLower() ?? "";
                if (string.IsNullOrEmpty(tenantKey) || string.IsNullOrEmpty(deviceIdOriginal)) return false;

                var dispositivos = await ObtenerDispositivosDirectosAsync(tenantKey);
                string realDeviceId = deviceIdOriginal;

                if (dispositivos != null)
                {
                    foreach (var dev in dispositivos)
                    {
                        if (dev.Key.Equals(deviceIdOriginal, StringComparison.OrdinalIgnoreCase) ||
                            (dev.Value.Alias != null && dev.Value.Alias.Equals(deviceIdOriginal, StringComparison.OrdinalIgnoreCase)))
                        {
                            realDeviceId = dev.Key;
                            break;
                        }
                    }
                }

                var token = await ObtenerTokenAccesoAsync();
                var url = string.IsNullOrEmpty(token)
                    ? $"{_firebaseBaseUrl}/companies/{tenantKey}/devices/{realDeviceId}/command.json"
                    : $"{_firebaseBaseUrl}/companies/{tenantKey}/devices/{realDeviceId}/command.json?access_token={token}";

                var payload = new { action = accion };
                var response = await _httpClient.PutAsJsonAsync(url, payload);
                return response.IsSuccessStatusCode;
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Error al enviar comando remoto: {ex.Message}");
                return false;
            }
        }

        public async Task<bool> EliminarDispositivoEmpresaAsync(string tenantId, string deviceId)
        {
            try
            {
                string tenantKey = tenantId?.Trim().ToLower() ?? "";
                if (string.IsNullOrEmpty(tenantKey) || string.IsNullOrEmpty(deviceId)) return false;

                var token = await ObtenerTokenAccesoAsync();
                var url = string.IsNullOrEmpty(token)
                    ? $"{_firebaseBaseUrl}/companies/{tenantKey}/devices/{deviceId}.json"
                    : $"{_firebaseBaseUrl}/companies/{tenantKey}/devices/{deviceId}.json?access_token={token}";

                var response = await _httpClient.DeleteAsync(url);

                if (response.IsSuccessStatusCode)
                {
                    await EliminarCarpetaSupabaseAsync($"companies/{tenantKey}/{deviceId}");
                }

                return response.IsSuccessStatusCode;
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Error al eliminar dispositivo: {ex.Message}");
                return false;
            }
        }

        public async Task<byte[]> GenerarRespaldoZipEmpresaAsync(string tenantId)
        {
            try
            {
                string tenantKey = tenantId?.Trim().ToLower() ?? "";
                if (string.IsNullOrEmpty(tenantKey)) return null;

                var registrosReales = await ObtenerAsistenciasPorTenantAsync(tenantKey);
                var empleados = await ObtenerEmpleadosPorTenantAsync(tenantKey);
                var config = await ObtenerConfiguracionAsistenciaAsync(tenantKey);
                var filasEvaluadas = AsistenciaEvaluadorService.ConstruirEvaluacionesConHuecos(
                    registrosReales, empleados, config, null, null);

                using var memoryStream = new MemoryStream();
                using (var archive = new ZipArchive(memoryStream, ZipArchiveMode.Create, true))
                {
                    // 1. Excel (.xlsx) con colores pastel y columna STATUS
                    var xlsxEntry = archive.CreateEntry($"respaldo_{tenantKey}_asistencias.xlsx");
                    using (var xlsxStream = xlsxEntry.Open())
                    using (var wb = new XLWorkbook())
                    {
                        var ws = wb.Worksheets.Add("Asistencias");
                        string[] headers =
                        {
                            "TenantId", "DeviceId", "EmpleadoId", "Nombre", "Puesto", "Sucursal",
                            "TipoJornada", "Fecha", "Entrada", "InicioDescanso", "FinDescanso",
                            "Salida", "FotoPath", "STATUS"
                        };

                        for (int c = 0; c < headers.Length; c++)
                        {
                            var cell = ws.Cell(1, c + 1);
                            cell.Value = headers[c];
                            cell.Style.Font.Bold = true;
                            cell.Style.Fill.BackgroundColor = XLColor.FromHtml("#1B2E33");
                            cell.Style.Font.FontColor = XLColor.FromHtml("#A2D2BE");
                        }

                        int row = 2;
                        foreach (var f in filasEvaluadas)
                        {
                            var r = f.Registro;
                            ws.Cell(row, 1).Value = tenantKey;
                            ws.Cell(row, 2).Value = r.DeviceId;
                            ws.Cell(row, 3).Value = r.EmpleadoId;
                            ws.Cell(row, 4).Value = r.Nombre;
                            ws.Cell(row, 5).Value = r.Puesto;
                            ws.Cell(row, 6).Value = r.Sucursal;
                            ws.Cell(row, 7).Value = r.TipoJornada;
                            ws.Cell(row, 8).Value = r.Fecha;
                            ws.Cell(row, 9).Value = r.Entrada;
                            ws.Cell(row, 10).Value = r.InicioDescanso;
                            ws.Cell(row, 11).Value = r.FinDescanso;
                            ws.Cell(row, 12).Value = r.Salida;
                            ws.Cell(row, 13).Value = r.FotoPath;
                            ws.Cell(row, 14).Value = f.StatusResumen;

                            ws.Cell(row, 9).Style.Fill.BackgroundColor = XLColor.FromHtml(AsistenciaEvaluadorService.HexFondoExcel(f.EstadoEntrada));
                            ws.Cell(row, 10).Style.Fill.BackgroundColor = XLColor.FromHtml(AsistenciaEvaluadorService.HexFondoExcel(f.EstadoInicioDescanso));
                            ws.Cell(row, 11).Style.Fill.BackgroundColor = XLColor.FromHtml(AsistenciaEvaluadorService.HexFondoExcel(f.EstadoFinDescanso));
                            ws.Cell(row, 12).Style.Fill.BackgroundColor = XLColor.FromHtml(AsistenciaEvaluadorService.HexFondoExcel(f.EstadoSalida));
                            row++;
                        }

                        ws.Columns().AdjustToContents();
                        wb.SaveAs(xlsxStream);
                    }

                    // 2. Fotos de Supabase Storage
                    var listaRutasFotos = new List<string>();
                    string listUrl = $"https://{_supabaseProjectId}.supabase.co/storage/v1/object/list/{_supabaseBucket}";
                    await ObtenerRutasArchivosRecursivoAsync(listUrl, $"companies/{tenantKey}", _supabaseApiKey, listaRutasFotos);

                    using var httpClientEx = new HttpClient();
                    foreach (var rutaRelativa in listaRutasFotos)
                    {
                        try
                        {
                            string downloadUrl = $"https://{_supabaseProjectId}.supabase.co/storage/v1/object/{_supabaseBucket}/{rutaRelativa}";
                            var requestMessage = new HttpRequestMessage(HttpMethod.Get, downloadUrl);
                            if (!string.IsNullOrEmpty(_supabaseApiKey))
                            {
                                requestMessage.Headers.Authorization = new AuthenticationHeaderValue("Bearer", _supabaseApiKey);
                            }

                            var response = await httpClientEx.SendAsync(requestMessage);
                            if (response.IsSuccessStatusCode)
                            {
                                var fotoBytes = await response.Content.ReadAsByteArrayAsync();
                                if (fotoBytes != null && fotoBytes.Length > 0)
                                {
                                    var fotoEntry = archive.CreateEntry($"fotos/{rutaRelativa}");
                                    using var fotoStream = fotoEntry.Open();
                                    await fotoStream.WriteAsync(fotoBytes, 0, fotoBytes.Length);
                                }
                            }
                        }
                        catch { }
                    }
                }

                return memoryStream.ToArray();
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Error generando ZIP de respaldo: {ex.Message}");
                return null;
            }
        }

        private async Task EliminarCarpetaSupabaseAsync(string folderPath)
        {
            try
            {
                var listUrl = $"https://{_supabaseProjectId}.supabase.co/storage/v1/object/list/{_supabaseBucket}";
                var todosLosArchivos = new List<string>();

                await ObtenerRutasArchivosRecursivoAsync(listUrl, folderPath, _supabaseApiKey, todosLosArchivos);

                if (todosLosArchivos.Count > 0)
                {
                    var deleteUrl = $"https://{_supabaseProjectId}.supabase.co/storage/v1/object/{_supabaseBucket}";
                    var deletePayload = new { prefixes = todosLosArchivos };

                    var deleteRequest = new HttpRequestMessage(HttpMethod.Delete, deleteUrl)
                    {
                        Content = JsonContent.Create(deletePayload)
                    };

                    if (!string.IsNullOrEmpty(_supabaseApiKey))
                    {
                        deleteRequest.Headers.Authorization = new AuthenticationHeaderValue("Bearer", _supabaseApiKey);
                    }

                    await _httpClient.SendAsync(deleteRequest);
                }
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Error al limpiar Supabase Storage: {ex.Message}");
            }
        }

        private async Task ObtenerRutasArchivosRecursivoAsync(string listUrl, string currentPrefix, string apiKey, List<string> acumuladorArchivos)
        {
            try
            {
                var requestBody = new { prefix = currentPrefix, limit = 100, offset = 0 };
                var requestMessage = new HttpRequestMessage(HttpMethod.Post, listUrl)
                {
                    Content = JsonContent.Create(requestBody)
                };

                if (!string.IsNullOrEmpty(apiKey))
                {
                    requestMessage.Headers.Authorization = new AuthenticationHeaderValue("Bearer", apiKey);
                }

                var response = await _httpClient.SendAsync(requestMessage);
                if (!response.IsSuccessStatusCode) return;

                var jsonString = await response.Content.ReadAsStringAsync();
                var items = JsonConvert.DeserializeObject<List<SupabaseStorageItem>>(jsonString);

                if (items != null)
                {
                    foreach (var item in items)
                    {
                        string fullPath = $"{currentPrefix}/{item.Name}";

                        if (string.IsNullOrEmpty(item.Id) && item.Metadata == null)
                        {
                            await ObtenerRutasArchivosRecursivoAsync(listUrl, fullPath, apiKey, acumuladorArchivos);
                        }
                        else
                        {
                            acumuladorArchivos.Add(fullPath);
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Error al explorar la ruta '{currentPrefix}': {ex.Message}");
            }
        }
    }
}