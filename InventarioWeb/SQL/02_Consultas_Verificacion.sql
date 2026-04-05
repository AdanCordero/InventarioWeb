-- ============================================================
--  SCRIPT DE VERIFICACIÓN — Inventario AC
--  Consultas útiles para revisar datos cargados
-- ============================================================

USE [Inventario AC];
GO

-- Ver últimos lotes cargados
SELECT TOP 20
    IdLote,
    NombreArchivo,
    COUNT(*)         AS Registros,
    MIN(FechaCarga)  AS FechaCarga
FROM dbo.Maestro
GROUP BY IdLote, NombreArchivo
ORDER BY MIN(FechaCarga) DESC;
GO

-- Ver todos los registros del lote más reciente
SELECT m.*
FROM dbo.Maestro m
INNER JOIN (
    SELECT TOP 1 IdLote FROM dbo.Maestro ORDER BY FechaCarga DESC
) lote ON m.IdLote = lote.IdLote
ORDER BY m.Id;
GO

-- Ver resultados guardados con su maestro
SELECT
    r.Id          AS IdResult,
    r.IdMaestro,
    r.CodigoLeido,
    r.CantidadLeida,
    r.CantidadAjustada,
    r.CantidadAjustada - r.CantidadLeida AS Diferencia,
    r.Descripcion,
    r.Observaciones,
    r.FechaHoraLectura,
    r.FechaGuardado,
    r.FechaModificacion
FROM dbo.Results r
ORDER BY r.FechaGuardado DESC;
GO

-- Resumen por lote (usando la vista)
SELECT * FROM dbo.vw_ResumenLotes ORDER BY FechaCarga DESC;
GO
