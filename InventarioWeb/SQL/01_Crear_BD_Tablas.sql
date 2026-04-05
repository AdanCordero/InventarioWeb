-- ============================================================
--  SCRIPT DE CREACIÓN — Base de datos: Inventario AC
--  Tablas: Maestro, Results
--  Ejecutar en SQL Server Management Studio (SSMS)
--  o con sqlcmd: sqlcmd -S SERVIDOR -i 01_Crear_BD_Tablas.sql
-- ============================================================

USE master;
GO

-- ── Crear base de datos si no existe ────────────────────────
IF NOT EXISTS (SELECT name FROM sys.databases WHERE name = N'Inventario AC')
BEGIN
    CREATE DATABASE [Inventario AC]
    COLLATE Latin1_General_CI_AS;
    PRINT 'Base de datos [Inventario AC] creada.';
END
ELSE
    PRINT 'Base de datos [Inventario AC] ya existe.';
GO

USE [Inventario AC];
GO

-- ============================================================
--  TABLA: Maestro
--  Almacena cada registro leído desde el archivo Excel.
--  Un nuevo lote por cada carga de archivo.
-- ============================================================
IF NOT EXISTS (
    SELECT 1 FROM sys.tables
    WHERE name = 'Maestro' AND schema_id = SCHEMA_ID('dbo')
)
BEGIN
    CREATE TABLE dbo.Maestro (
        Id                INT           IDENTITY(1,1)  NOT NULL,
        IdLote            UNIQUEIDENTIFIER              NOT NULL,   -- agrupa todos los registros de una misma carga
        NombreArchivo     NVARCHAR(260)                 NOT NULL,
        CodigoLeido       NVARCHAR(100)                 NOT NULL,
        CantidadLeida     DECIMAL(18,4)                 NOT NULL,
        FechaHoraLectura  DATETIME2(0)                  NOT NULL,
        FechaCarga        DATETIME2(0)                  NOT NULL    DEFAULT GETDATE(),

        CONSTRAINT PK_Maestro PRIMARY KEY CLUSTERED (Id ASC)
    );

    CREATE NONCLUSTERED INDEX IX_Maestro_IdLote
        ON dbo.Maestro (IdLote);

    CREATE NONCLUSTERED INDEX IX_Maestro_FechaHoraLectura
        ON dbo.Maestro (FechaHoraLectura);

    PRINT 'Tabla dbo.Maestro creada.';
END
ELSE
    PRINT 'Tabla dbo.Maestro ya existe.';
GO

-- ============================================================
--  TABLA: Results
--  Almacena los resultados editados/confirmados en la grilla.
--  Se inserta/actualiza al presionar "Guardar Cambios".
-- ============================================================
IF NOT EXISTS (
    SELECT 1 FROM sys.tables
    WHERE name = 'Results' AND schema_id = SCHEMA_ID('dbo')
)
BEGIN
    CREATE TABLE dbo.Results (
        Id                INT           IDENTITY(1,1)  NOT NULL,
        IdMaestro         INT                           NOT NULL,   -- FK a Maestro.Id
        IdLote            UNIQUEIDENTIFIER              NOT NULL,
        CodigoLeido       NVARCHAR(100)                 NOT NULL,
        CantidadLeida     DECIMAL(18,4)                 NOT NULL,
        FechaHoraLectura  DATETIME2(0)                  NOT NULL,
        Descripcion       NVARCHAR(500)                 NOT NULL    DEFAULT '',
        Observaciones     NVARCHAR(1000)                NOT NULL    DEFAULT '',
        CantidadAjustada  DECIMAL(18,4)                 NOT NULL,
        FechaGuardado     DATETIME2(0)                  NOT NULL    DEFAULT GETDATE(),
        FechaModificacion DATETIME2(0)                      NULL,

        CONSTRAINT PK_Results PRIMARY KEY CLUSTERED (Id ASC),
        CONSTRAINT FK_Results_Maestro FOREIGN KEY (IdMaestro)
            REFERENCES dbo.Maestro (Id)
            ON DELETE CASCADE
    );

    CREATE NONCLUSTERED INDEX IX_Results_IdMaestro
        ON dbo.Results (IdMaestro);

    CREATE NONCLUSTERED INDEX IX_Results_IdLote
        ON dbo.Results (IdLote);

    CREATE NONCLUSTERED INDEX IX_Results_FechaHoraLectura
        ON dbo.Results (FechaHoraLectura);

    PRINT 'Tabla dbo.Results creada.';
END
ELSE
    PRINT 'Tabla dbo.Results ya existe.';
GO

-- ============================================================
--  STORED PROCEDURE: sp_InsertarMaestroLote
--  Inserta múltiples filas en Maestro a partir de un lote JSON
-- ============================================================
IF OBJECT_ID('dbo.sp_InsertarMaestroLote', 'P') IS NOT NULL
    DROP PROCEDURE dbo.sp_InsertarMaestroLote;
GO

CREATE PROCEDURE dbo.sp_InsertarMaestroLote
    @IdLote         UNIQUEIDENTIFIER,
    @NombreArchivo  NVARCHAR(260),
    @DatosJson      NVARCHAR(MAX)   -- Array JSON con los registros
AS
BEGIN
    SET NOCOUNT ON;
    SET XACT_ABORT ON;

    BEGIN TRANSACTION;
    BEGIN TRY

        INSERT INTO dbo.Maestro (IdLote, NombreArchivo, CodigoLeido, CantidadLeida, FechaHoraLectura, FechaCarga)
        SELECT
            @IdLote,
            @NombreArchivo,
            j.CodigoLeido,
            j.CantidadLeida,
            j.FechaHoraLectura,
            GETDATE()
        FROM OPENJSON(@DatosJson)
        WITH (
            CodigoLeido      NVARCHAR(100)  '$.CodigoLeido',
            CantidadLeida    DECIMAL(18,4)  '$.CantidadLeida',
            FechaHoraLectura DATETIME2(0)   '$.FechaHoraLectura'
        ) AS j;

        COMMIT TRANSACTION;

        -- Devolver los registros insertados con sus Id generados
        SELECT Id, IdLote, CodigoLeido, CantidadLeida, FechaHoraLectura, FechaCarga
        FROM dbo.Maestro
        WHERE IdLote = @IdLote
        ORDER BY Id;

    END TRY
    BEGIN CATCH
        IF @@TRANCOUNT > 0 ROLLBACK TRANSACTION;
        THROW;
    END CATCH
END;
GO

-- ============================================================
--  STORED PROCEDURE: sp_GuardarResults
--  INSERT o UPDATE en Results usando MERGE (upsert por IdMaestro)
-- ============================================================
IF OBJECT_ID('dbo.sp_GuardarResults', 'P') IS NOT NULL
    DROP PROCEDURE dbo.sp_GuardarResults;
GO

CREATE PROCEDURE dbo.sp_GuardarResults
    @DatosJson NVARCHAR(MAX)
AS
BEGIN
    SET NOCOUNT ON;
    SET XACT_ABORT ON;

    BEGIN TRANSACTION;
    BEGIN TRY

        MERGE dbo.Results AS tgt
        USING (
            SELECT
                j.IdMaestro,
                j.IdLote,
                j.CodigoLeido,
                j.CantidadLeida,
                j.FechaHoraLectura,
                ISNULL(j.Descripcion,    '')  AS Descripcion,
                ISNULL(j.Observaciones,  '')  AS Observaciones,
                ISNULL(j.CantidadAjustada, j.CantidadLeida) AS CantidadAjustada
            FROM OPENJSON(@DatosJson)
            WITH (
                IdMaestro        INT              '$.IdMaestro',
                IdLote           UNIQUEIDENTIFIER '$.IdLote',
                CodigoLeido      NVARCHAR(100)    '$.CodigoLeido',
                CantidadLeida    DECIMAL(18,4)    '$.CantidadLeida',
                FechaHoraLectura DATETIME2(0)     '$.FechaHoraLectura',
                Descripcion      NVARCHAR(500)    '$.Descripcion',
                Observaciones    NVARCHAR(1000)   '$.Observaciones',
                CantidadAjustada DECIMAL(18,4)    '$.CantidadAjustada'
            ) AS j
        ) AS src ON tgt.IdMaestro = src.IdMaestro

        WHEN MATCHED THEN
            UPDATE SET
                tgt.CodigoLeido      = src.CodigoLeido,
                tgt.CantidadLeida    = src.CantidadLeida,
                tgt.FechaHoraLectura = src.FechaHoraLectura,
                tgt.Descripcion      = src.Descripcion,
                tgt.Observaciones    = src.Observaciones,
                tgt.CantidadAjustada = src.CantidadAjustada,
                tgt.FechaModificacion = GETDATE()

        WHEN NOT MATCHED BY TARGET THEN
            INSERT (IdMaestro, IdLote, CodigoLeido, CantidadLeida,
                    FechaHoraLectura, Descripcion, Observaciones,
                    CantidadAjustada, FechaGuardado)
            VALUES (src.IdMaestro, src.IdLote, src.CodigoLeido, src.CantidadLeida,
                    src.FechaHoraLectura, src.Descripcion, src.Observaciones,
                    src.CantidadAjustada, GETDATE());

        COMMIT TRANSACTION;

        SELECT @@ROWCOUNT AS RegistrosAfectados;

    END TRY
    BEGIN CATCH
        IF @@TRANCOUNT > 0 ROLLBACK TRANSACTION;
        THROW;
    END CATCH
END;
GO

-- ============================================================
--  VISTAS DE CONSULTA (opcionales, útiles para reportes)
-- ============================================================

-- Vista: resumen por lote
IF OBJECT_ID('dbo.vw_ResumenLotes', 'V') IS NOT NULL
    DROP VIEW dbo.vw_ResumenLotes;
GO
CREATE VIEW dbo.vw_ResumenLotes AS
SELECT
    m.IdLote,
    m.NombreArchivo,
    MIN(m.FechaCarga)           AS FechaCarga,
    COUNT(*)                    AS TotalRegistros,
    SUM(m.CantidadLeida)        AS TotalCantidadLeida,
    COUNT(r.Id)                 AS RegistrosGuardados,
    SUM(r.CantidadAjustada)     AS TotalCantidadAjustada
FROM dbo.Maestro m
LEFT JOIN dbo.Results r ON r.IdMaestro = m.Id
GROUP BY m.IdLote, m.NombreArchivo;
GO

PRINT '=== Script ejecutado correctamente ===';
GO
