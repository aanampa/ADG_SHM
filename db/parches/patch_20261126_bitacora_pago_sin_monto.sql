-- =============================================================================
-- PARCHE: Quitar el monto de la bitacora de pago ya registrada
-- =============================================================================
-- Descripcion : SAP no puede informar el importe pagado por cada factura (agrupa varias
--               facturas y aplica descuentos sobre el total). La compania medica ve la
--               bitacora de su factura, por eso se quita el monto de los textos ya guardados.
--               El codigo nuevo ya no lo incluye en los registros que crea.
-- Autor       : ADG Antonio
-- Fecha       : 2026-11-26
-- Ambiente    : Todos
-- Base        : XEPDB1 / usuario shm_dev
-- Impacto     : Solo cambia SHM_BITACORA.DESCRIPCION de las acciones FACTURA_PAGADA y
--               ACTUALIZAR_ESTADO_PAGO que contienen un importe. Se guarda un respaldo.
-- =============================================================================
-- INSTRUCCIONES DE APLICACION
--   1. Conectar como shm_dev al ambiente correspondiente
--   2. Ejecutar el PASO 1 y revisar: DESCRIPCION_NUEVA es como quedara cada registro
--   3. Ejecutar el PASO 2 (respaldo) una sola vez
--   4. Ejecutar el PASO 3 (UPDATE). No hace COMMIT: revisar la cantidad de filas, que debe
--      coincidir con la del PASO 1, y ejecutar COMMIT (o ROLLBACK)
--   5. Verificar con el PASO 4 (no debe devolver filas)
--   Aplicar DESPUES de publicar el Portal Administrativo y el servicio de pagos; si se
--   aplica antes, el codigo anterior puede volver a registrar textos con monto.
-- =============================================================================


-- -----------------------------------------------------------------------------
-- PASO 1 - Registros afectados y como quedaran (solo consulta)
-- -----------------------------------------------------------------------------
SELECT b.ID_BITACORA, b.ID_ENTIDAD AS ID_PRODUCCION, b.ACCION,
       b.DESCRIPCION AS DESCRIPCION_ACTUAL,
       REGEXP_REPLACE(
         REGEXP_REPLACE(
           REGEXP_REPLACE(
             REGEXP_REPLACE(b.DESCRIPCION,
               '^Factura pagada\. monto (S/|US\$) -?[0-9,]+\.[0-9]{2}\.$', 'Factura registrada como pagada.'),
             ', monto (S/|US\$) -?[0-9,]+\.[0-9]{2}', ''),
           ' \((S/|US\$) -?[0-9,]+\.[0-9]{2}\)', ''),
         ', (S/|US\$) -?[0-9,]+\.[0-9]{2}\)', ')') AS DESCRIPCION_NUEVA
  FROM SHM_BITACORA b
 WHERE b.ENTIDAD = 'SHM_PRODUCCION'
   AND b.ACCION IN ('FACTURA_PAGADA', 'ACTUALIZAR_ESTADO_PAGO')
   AND REGEXP_LIKE(b.DESCRIPCION, '(S/|US\$) -?[0-9,]+\.[0-9]{2}')
 ORDER BY b.ID_BITACORA
/


-- -----------------------------------------------------------------------------
-- PASO 2 - Respaldo (ejecutar una sola vez; ORA-00955 = el respaldo ya existe)
-- -----------------------------------------------------------------------------
CREATE TABLE SHM_BITACORA_BK_20261126 AS
SELECT ID_BITACORA, DESCRIPCION
  FROM SHM_BITACORA
 WHERE ENTIDAD = 'SHM_PRODUCCION'
   AND ACCION IN ('FACTURA_PAGADA', 'ACTUALIZAR_ESTADO_PAGO')
   AND REGEXP_LIKE(DESCRIPCION, '(S/|US\$) -?[0-9,]+\.[0-9]{2}')
/


-- -----------------------------------------------------------------------------
-- PASO 3 - Correccion (no hace COMMIT)
-- -----------------------------------------------------------------------------
UPDATE SHM_BITACORA
   SET DESCRIPCION =
       REGEXP_REPLACE(
         REGEXP_REPLACE(
           REGEXP_REPLACE(
             REGEXP_REPLACE(DESCRIPCION,
               '^Factura pagada\. monto (S/|US\$) -?[0-9,]+\.[0-9]{2}\.$', 'Factura registrada como pagada.'),
             ', monto (S/|US\$) -?[0-9,]+\.[0-9]{2}', ''),
           ' \((S/|US\$) -?[0-9,]+\.[0-9]{2}\)', ''),
         ', (S/|US\$) -?[0-9,]+\.[0-9]{2}\)', ')'),
       FECHA_MODIFICACION = SYSDATE,
       ID_MODIFICADOR = 1
 WHERE ENTIDAD = 'SHM_PRODUCCION'
   AND ACCION IN ('FACTURA_PAGADA', 'ACTUALIZAR_ESTADO_PAGO')
   AND REGEXP_LIKE(DESCRIPCION, '(S/|US\$) -?[0-9,]+\.[0-9]{2}')
/

-- COMMIT;
-- ROLLBACK;


-- -----------------------------------------------------------------------------
-- PASO 4 - Verificacion (no debe devolver filas)
-- -----------------------------------------------------------------------------
SELECT ID_BITACORA, DESCRIPCION
  FROM SHM_BITACORA
 WHERE ENTIDAD = 'SHM_PRODUCCION'
   AND ACCION IN ('FACTURA_PAGADA', 'ACTUALIZAR_ESTADO_PAGO')
   AND REGEXP_LIKE(DESCRIPCION, '(S/|US\$) -?[0-9,]+\.[0-9]{2}')
/

-- Para deshacer despues del COMMIT:
-- UPDATE SHM_BITACORA b SET DESCRIPCION = (SELECT k.DESCRIPCION FROM SHM_BITACORA_BK_20261126 k WHERE k.ID_BITACORA = b.ID_BITACORA)
--  WHERE b.ID_BITACORA IN (SELECT ID_BITACORA FROM SHM_BITACORA_BK_20261126);
-- COMMIT;
