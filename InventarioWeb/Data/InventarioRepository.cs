using InventarioWeb.Models;
using Microsoft.Data.SqlClient;
using System.Data;
using System.Text.Json;

namespace InventarioWeb.Data
{
    /// <summary>
    /// Repositorio de acceso a datos para las tablas Maestro y Results.
    /// Usa ADO.NET puro con Microsoft.Data.SqlClient — sin ORM.
    /// </summary>
    public class InventarioRepository
    {
        private readonly string _connectionString;

        public InventarioRepository(string connectionString)
        {
            _connectionString = connectionString;
        }

        // ════════════════════════════════════════════════════
        //  MAESTRO — Insertar lote desde Excel
        // ════════════════════════════════════════════════════

        /// <summary>
        /// Inserta todos los registros de un lote en dbo.Maestro
        /// usando el stored procedure sp_InsertarMaestroLote.
        /// Devuelve la lista con los Id generados por SQL Server.
        /// </summary>
        public async Task<List<InventarioItem>> InsertarMaestroLoteAsync(
            Guid idLote,
            string nombreArchivo,
            List<InventarioItem> items)
        {
            // Serializar sólo los campos que necesita el SP
            var dtos = items.Select(i => new
            {
                i.CodigoLeido,
                i.CantidadLeida,
                FechaHoraLectura = i.FechaHoraLectura.ToString("yyyy-MM-ddTHH:mm:ss")
            });

            var json = JsonSerializer.Serialize(dtos);

            var result = new List<InventarioItem>();

            using var conn = new SqlConnection(_connectionString);
            await conn.OpenAsync();

            using var cmd = new SqlCommand("dbo.sp_InsertarMaestroLote", conn)
            {
                CommandType = CommandType.StoredProcedure,
                CommandTimeout = 120
            };

            cmd.Parameters.Add(new SqlParameter("@IdLote",        SqlDbType.UniqueIdentifier) { Value = idLote });
            cmd.Parameters.Add(new SqlParameter("@NombreArchivo", SqlDbType.NVarChar, 260)    { Value = nombreArchivo });
            cmd.Parameters.Add(new SqlParameter("@DatosJson",     SqlDbType.NVarChar, -1)     { Value = json });

            using var reader = await cmd.ExecuteReaderAsync();
            int localId = 1;
            while (await reader.ReadAsync())
            {
                result.Add(new InventarioItem
                {
                    IdMaestro        = reader.GetInt32(reader.GetOrdinal("Id")),
                    Id               = localId++,
                    IdLote           = reader.GetGuid(reader.GetOrdinal("IdLote")),
                    CodigoLeido      = reader.GetString(reader.GetOrdinal("CodigoLeido")),
                    CantidadLeida    = reader.GetDecimal(reader.GetOrdinal("CantidadLeida")),
                    FechaHoraLectura = reader.GetDateTime(reader.GetOrdinal("FechaHoraLectura")),
                    CantidadAjustada = reader.GetDecimal(reader.GetOrdinal("CantidadLeida"))
                });
            }

            return result;
        }

        // ════════════════════════════════════════════════════
        //  RESULTS — Guardar ediciones de la grilla
        // ════════════════════════════════════════════════════

        /// <summary>
        /// Hace UPSERT en dbo.Results para todos los items editados,
        /// usando el stored procedure sp_GuardarResults.
        /// Devuelve cantidad de filas afectadas.
        /// </summary>
        public async Task<int> GuardarResultsAsync(List<InventarioItem> items)
        {
            var dtos = items.Select(i => new
            {
                i.IdMaestro,
                IdLote           = i.IdLote.ToString(),
                i.CodigoLeido,
                i.CantidadLeida,
                FechaHoraLectura = i.FechaHoraLectura.ToString("yyyy-MM-ddTHH:mm:ss"),
                i.Descripcion,
                i.Observaciones,
                CantidadAjustada = i.CantidadAjustada ?? i.CantidadLeida
            });

            var json = JsonSerializer.Serialize(dtos);

            using var conn = new SqlConnection(_connectionString);
            await conn.OpenAsync();

            using var cmd = new SqlCommand("dbo.sp_GuardarResults", conn)
            {
                CommandType = CommandType.StoredProcedure,
                CommandTimeout = 120
            };

            cmd.Parameters.Add(new SqlParameter("@DatosJson", SqlDbType.NVarChar, -1) { Value = json });

            using var reader = await cmd.ExecuteReaderAsync();
            if (await reader.ReadAsync())
                return reader.GetInt32(0);

            return 0;
        }

        // ════════════════════════════════════════════════════
        //  RESULTS — Leer datos guardados (para exportar)
        // ════════════════════════════════════════════════════

        /// <summary>
        /// Lee los registros de Results filtrando opcionalmente por rango de fechas.
        /// Devuelve InventarioItem para reutilizar la lógica de exportación existente.
        /// </summary>
        public async Task<List<InventarioItem>> ObtenerResultsAsync(
            DateTime? fechaDesde = null,
            DateTime? fechaHasta = null)
        {
            var lista = new List<InventarioItem>();

            var sql = @"
                SELECT
                    r.Id,
                    r.IdMaestro,
                    r.IdLote,
                    r.CodigoLeido,
                    r.CantidadLeida,
                    r.FechaHoraLectura,
                    r.Descripcion,
                    r.Observaciones,
                    r.CantidadAjustada
                FROM dbo.Results r
                WHERE 1 = 1
                  AND (@FechaDesde IS NULL OR r.FechaHoraLectura >= @FechaDesde)
                  AND (@FechaHasta IS NULL OR r.FechaHoraLectura <  DATEADD(day,1,@FechaHasta))
                ORDER BY r.Id;";

            using var conn = new SqlConnection(_connectionString);
            await conn.OpenAsync();

            using var cmd = new SqlCommand(sql, conn) { CommandTimeout = 60 };

            cmd.Parameters.Add(new SqlParameter("@FechaDesde", SqlDbType.DateTime2)
                { Value = (object?)fechaDesde ?? DBNull.Value });
            cmd.Parameters.Add(new SqlParameter("@FechaHasta", SqlDbType.DateTime2)
                { Value = (object?)fechaHasta ?? DBNull.Value });

            using var reader = await cmd.ExecuteReaderAsync();
            int localId = 1;
            while (await reader.ReadAsync())
            {
                lista.Add(new InventarioItem
                {
                    Id               = localId++,
                    IdMaestro        = reader.GetInt32(reader.GetOrdinal("IdMaestro")),
                    IdLote           = reader.GetGuid(reader.GetOrdinal("IdLote")),
                    CodigoLeido      = reader.GetString(reader.GetOrdinal("CodigoLeido")),
                    CantidadLeida    = reader.GetDecimal(reader.GetOrdinal("CantidadLeida")),
                    FechaHoraLectura = reader.GetDateTime(reader.GetOrdinal("FechaHoraLectura")),
                    Descripcion      = reader.IsDBNull(reader.GetOrdinal("Descripcion"))
                                           ? "" : reader.GetString(reader.GetOrdinal("Descripcion")),
                    Observaciones    = reader.IsDBNull(reader.GetOrdinal("Observaciones"))
                                           ? "" : reader.GetString(reader.GetOrdinal("Observaciones")),
                    CantidadAjustada = reader.GetDecimal(reader.GetOrdinal("CantidadAjustada"))
                });
            }

            return lista;
        }

        // ════════════════════════════════════════════════════
        //  Verificar conectividad
        // ════════════════════════════════════════════════════
        public async Task<bool> TestConexionAsync()
        {
            try
            {
                using var conn = new SqlConnection(_connectionString);
                await conn.OpenAsync();
                return true;
            }
            catch
            {
                return false;
            }
        }
    }
}
