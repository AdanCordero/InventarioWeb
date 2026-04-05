using ClosedXML.Excel;
using InventarioWeb.Data;
using InventarioWeb.Models;
using Microsoft.AspNetCore.Mvc;
using System.Text.Json;

namespace InventarioWeb.Controllers
{
    public class HomeController : Controller
    {
        private const string SessionKey     = "InventarioItems";
        private const string SessionLoteKey = "IdLote";

        private readonly InventarioRepository _repo;
        private readonly ILogger<HomeController> _logger;

        public HomeController(InventarioRepository repo, ILogger<HomeController> logger)
        {
            _repo   = repo;
            _logger = logger;
        }

        // ─── GET: Página principal ───────────────────────────────────────────
        public IActionResult Index()
        {
            var vm = new InventarioViewModel
            {
                Items = ObtenerItemsDeSesion()
            };
            vm.TotalRegistros    = vm.Items.Count;
            vm.RegistrosFiltrados = vm.Items.Count;
            return View(vm);
        }

        // ─── POST: Carga de archivo Excel → INSERT en Maestro ────────────────
        [HttpPost]
        [RequestSizeLimit(20 * 1024 * 1024)]
        public async Task<IActionResult> CargarExcel(IFormFile archivoExcel)
        {
            var vm = new InventarioViewModel { Items = ObtenerItemsDeSesion() };

            if (archivoExcel == null || archivoExcel.Length == 0)
            {
                vm.MensajeError = "Por favor seleccione un archivo Excel válido.";
                ActualizarContadores(vm);
                return View("Index", vm);
            }

            var ext = Path.GetExtension(archivoExcel.FileName).ToLowerInvariant();
            if (ext != ".xlsx" && ext != ".xls")
            {
                vm.MensajeError = "El archivo debe ser formato Excel (.xlsx o .xls).";
                ActualizarContadores(vm);
                return View("Index", vm);
            }

            try
            {
                // 1. Parsear Excel
                var itemsRaw = new List<InventarioItem>();
                using (var stream = archivoExcel.OpenReadStream())
                using (var wb     = new XLWorkbook(stream))
                {
                    var hoja  = wb.Worksheets.First();
                    var filas = hoja.RowsUsed().Skip(1);

                    foreach (var fila in filas)
                    {
                        var codigo     = fila.Cell(1).GetString().Trim();
                        var cantStr    = fila.Cell(2).GetString().Trim();
                        var fechaCell  = fila.Cell(3);

                        if (string.IsNullOrEmpty(codigo)) continue;

                        decimal.TryParse(
                            cantStr.Replace(",", "."),
                            System.Globalization.NumberStyles.Any,
                            System.Globalization.CultureInfo.InvariantCulture,
                            out decimal cantidad);

                        DateTime fechaHora = DateTime.Now;
                        if (fechaCell.DataType == XLDataType.DateTime)
                            fechaHora = fechaCell.GetDateTime();
                        else
                            DateTime.TryParse(fechaCell.GetString(), out fechaHora);

                        itemsRaw.Add(new InventarioItem
                        {
                            CodigoLeido      = codigo,
                            CantidadLeida    = cantidad,
                            FechaHoraLectura = fechaHora,
                            CantidadAjustada = cantidad
                        });
                    }
                }

                if (!itemsRaw.Any())
                {
                    vm.MensajeError = "El archivo no contiene registros válidos.";
                    ActualizarContadores(vm);
                    return View("Index", vm);
                }

                // 2. Insertar en SQL Server — tabla Maestro
                var idLote    = Guid.NewGuid();
                var itemsSQL  = await _repo.InsertarMaestroLoteAsync(
                                    idLote,
                                    archivoExcel.FileName,
                                    itemsRaw);

                // 3. Persistir en sesión
                GuardarItemsEnSesion(itemsSQL);
                HttpContext.Session.SetString(SessionLoteKey, idLote.ToString());

                vm.Items         = itemsSQL;
                vm.MensajeExito  = $"Archivo cargado y guardado en BD. {itemsSQL.Count} registro(s) insertado(s) en Maestro.";
                vm.TotalRegistros = vm.RegistrosFiltrados = itemsSQL.Count;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error al cargar Excel");
                vm.MensajeError = $"Error al procesar el archivo: {ex.Message}";
                ActualizarContadores(vm);
            }

            return View("Index", vm);
        }

        // ─── POST: Guardar edición → UPSERT en Results ───────────────────────
        [HttpPost]
        public async Task<IActionResult> GuardarEdicion([FromBody] List<InventarioItem> itemsEditados)
        {
            if (itemsEditados == null || !itemsEditados.Any())
                return Json(new { ok = false, mensaje = "No hay datos para guardar." });

            try
            {
                // Recuperar IdLote de sesión si los items no lo traen
                var loteStr = HttpContext.Session.GetString(SessionLoteKey);
                if (!string.IsNullOrEmpty(loteStr) && Guid.TryParse(loteStr, out var loteGuid))
                    foreach (var i in itemsEditados.Where(x => x.IdLote == Guid.Empty))
                        i.IdLote = loteGuid;

                // Guardar en sesión
                GuardarItemsEnSesion(itemsEditados);

                // INSERT/UPDATE en Results
                var afectados = await _repo.GuardarResultsAsync(itemsEditados);

                return Json(new
                {
                    ok      = true,
                    mensaje = $"{afectados} registro(s) guardado(s) en Results."
                });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error al guardar Results");
                return Json(new { ok = false, mensaje = $"Error en BD: {ex.Message}" });
            }
        }

        // ─── GET: Exportar a Excel ────────────────────────────────────────────
        [HttpGet]
        public IActionResult ExportarExcel(string? fechaDesde, string? fechaHasta)
        {
            var items = ObtenerItemsDeSesion();

            if (DateTime.TryParse(fechaDesde, out var dDesde))
                items = items.Where(i => i.FechaHoraLectura.Date >= dDesde.Date).ToList();
            if (DateTime.TryParse(fechaHasta, out var dHasta))
                items = items.Where(i => i.FechaHoraLectura.Date <= dHasta.Date).ToList();

            using var workbook = new XLWorkbook();
            var ws = workbook.Worksheets.Add("Inventario");

            // Encabezados
            var headers = new[]
            {
                "ID", "ID Maestro", "Código Leído", "Cantidad Leída",
                "Fecha/Hora Lectura", "Descripción",
                "Observaciones", "Cantidad Ajustada"
            };
            for (int c = 0; c < headers.Length; c++)
            {
                var cell = ws.Cell(1, c + 1);
                cell.Value = headers[c];
                cell.Style.Font.Bold = true;
                cell.Style.Fill.BackgroundColor = XLColor.FromHtml("#1a3a5c");
                cell.Style.Font.FontColor = XLColor.White;
                cell.Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Center;
            }

            // Datos
            for (int r = 0; r < items.Count; r++)
            {
                var item = items[r];
                var row  = r + 2;
                ws.Cell(row, 1).Value = item.Id;
                ws.Cell(row, 2).Value = item.IdMaestro;
                ws.Cell(row, 3).Value = item.CodigoLeido;
                ws.Cell(row, 4).Value = item.CantidadLeida;
                ws.Cell(row, 5).Value = item.FechaHoraLectura.ToString("dd/MM/yyyy HH:mm:ss");
                ws.Cell(row, 6).Value = item.Descripcion;
                ws.Cell(row, 7).Value = item.Observaciones;
                ws.Cell(row, 8).Value = item.CantidadAjustada ?? item.CantidadLeida;

                if (r % 2 == 1)
                    ws.Row(row).Style.Fill.BackgroundColor = XLColor.FromHtml("#f0f4f8");
            }

            ws.Columns().AdjustToContents();

            var totalRow = items.Count + 2;
            ws.Cell(totalRow, 3).Value = "TOTAL REGISTROS:";
            ws.Cell(totalRow, 3).Style.Font.Bold = true;
            ws.Cell(totalRow, 4).Value = items.Count;
            ws.Cell(totalRow, 4).Style.Font.Bold = true;

            using var stream = new MemoryStream();
            workbook.SaveAs(stream);

            var fileName = $"Inventario_{DateTime.Now:yyyyMMdd_HHmmss}.xlsx";
            return File(stream.ToArray(),
                "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet",
                fileName);
        }

        // ─── POST: Filtrar por fecha (AJAX) ──────────────────────────────────
        [HttpPost]
        public IActionResult FiltrarItems([FromBody] FiltroRequest filtro)
        {
            var items = ObtenerItemsDeSesion();

            if (DateTime.TryParse(filtro.FechaDesde, out var dDesde))
                items = items.Where(i => i.FechaHoraLectura.Date >= dDesde.Date).ToList();
            if (DateTime.TryParse(filtro.FechaHasta, out var dHasta))
                items = items.Where(i => i.FechaHoraLectura.Date <= dHasta.Date).ToList();

            return Json(new
            {
                ok       = true,
                items,
                total    = ObtenerItemsDeSesion().Count,
                filtrados = items.Count
            });
        }

        // ─── POST: Limpiar datos de sesión ────────────────────────────────────
        [HttpPost]
        public IActionResult LimpiarDatos()
        {
            HttpContext.Session.Remove(SessionKey);
            HttpContext.Session.Remove(SessionLoteKey);
            return Json(new { ok = true });
        }

        // ─── GET: Test de conexión SQL ────────────────────────────────────────
        [HttpGet]
        public async Task<IActionResult> TestConexion()
        {
            var ok = await _repo.TestConexionAsync();
            return Json(new
            {
                ok,
                mensaje = ok ? "Conexión a SQL Server exitosa." : "No se pudo conectar a SQL Server."
            });
        }

        // ─── Helpers ──────────────────────────────────────────────────────────
        private List<InventarioItem> ObtenerItemsDeSesion()
        {
            var json = HttpContext.Session.GetString(SessionKey);
            if (string.IsNullOrEmpty(json)) return new List<InventarioItem>();
            return JsonSerializer.Deserialize<List<InventarioItem>>(json) ?? new List<InventarioItem>();
        }

        private void GuardarItemsEnSesion(List<InventarioItem> items)
        {
            HttpContext.Session.SetString(SessionKey, JsonSerializer.Serialize(items));
        }

        private static void ActualizarContadores(InventarioViewModel vm)
        {
            vm.TotalRegistros    = vm.Items.Count;
            vm.RegistrosFiltrados = vm.Items.Count;
        }

        public IActionResult Error() => View();
    }

    public class FiltroRequest
    {
        public string? FechaDesde { get; set; }
        public string? FechaHasta { get; set; }
    }
}
