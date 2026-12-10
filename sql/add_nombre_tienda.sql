/* Ejecutar una sola vez en la base de datos CreditosDB.
   Respalda la base de datos antes de ejecutar este script. */

IF COL_LENGTH('dbo.Usuarios', 'NombreTienda') IS NULL
BEGIN
    ALTER TABLE dbo.Usuarios ADD NombreTienda NVARCHAR(150) NULL;
END;
GO

UPDATE dbo.Usuarios
SET NombreTienda = LEFT(CONCAT(N'Tienda de ', Nombre), 150)
WHERE NULLIF(LTRIM(RTRIM(NombreTienda)), N'') IS NULL;
GO

ALTER TABLE dbo.Usuarios ALTER COLUMN NombreTienda NVARCHAR(150) NOT NULL;
GO
