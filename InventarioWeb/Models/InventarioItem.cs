using System.ComponentModel.DataAnnotations;

namespace InventarioWeb.Models
{
    public class InventarioItem
    {
        // Clave de la tabla Maestro en SQL
        public int IdMaestro { get; set; }

        // Id local para la grilla (posición en lista)
        public int Id { get; set; }

        // Lote de carga (agrupa todos los registros de un mismo archivo)
        public Guid IdLote { get; set; }

        [Display(Name = "Código Leído")]
        public string CodigoLeido { get; set; } = string.Empty;

        [Display(Name = "Cantidad Leída")]
        public decimal CantidadLeida { get; set; }

        [Display(Name = "Fecha/Hora de Lectura")]
        [DataType(DataType.DateTime)]
        public DateTime FechaHoraLectura { get; set; }

        // Campos editables (se guardan en tabla Results)
        [Display(Name = "Descripción")]
        public string Descripcion { get; set; } = string.Empty;

        [Display(Name = "Observaciones")]
        public string Observaciones { get; set; } = string.Empty;

        [Display(Name = "Cantidad Ajustada")]
        public decimal? CantidadAjustada { get; set; }
    }

    public class InventarioViewModel
    {
        public List<InventarioItem> Items { get; set; } = new();
        public string? FechaDesde { get; set; }
        public string? FechaHasta { get; set; }
        public string? MensajeError { get; set; }
        public string? MensajeExito { get; set; }
        public int TotalRegistros { get; set; }
        public int RegistrosFiltrados { get; set; }
    }
}
