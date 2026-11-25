-- =====================================================================
-- Revertir producciones pagadas para volver a probar el servicio de pagos (SOLO PRUEBAS)
--
-- Deja cada factura como estaba antes del pago:
--   * SHM_PRODUCCION: ESTADO = FACTURA_ORDEN_PAGO, datos de pago (PAGO_*) y marca de aviso en NULL.
--   * SHM_ORDEN_PAGO: de PAGADO vuelve a APROBADO (solo las ordenes que estan PAGADO).
--   * SHM_BITACORA: desactiva (ACTIVO = 0) las entradas del pago de esas facturas y de sus ordenes
--     (ACTUALIZAR_ESTADO_PAGO, FACTURA_PAGADA, AVISO_PAGO, ORDEN_PAGADA). No se borra nada.
--
-- Uso:
--   1. Cambiar la lista de IDs en las 3 sentencias (buscar "IDS A REVERTIR").
--   2. Ejecutar PASO 1 y revisar.
--   3. Ejecutar PASO 2 y revisar "filas actualizadas".
--   4. COMMIT (o ROLLBACK si algo no cuadra).
--   5. Ejecutar PASO 3 para verificar.
--
-- Despues, el servicio vuelve a consultar estas facturas a SAP en su siguiente ciclo. Para probarlo:
--   * SAP debe seguir informando la factura como PAGADA/PAGADO.
--   * SINCRONIZACION_PAGOS_MARCAR_PAGADA = 'S' para que pase otra vez a FACTURA_PAGADA.
--   * SINCRONIZACION_PAGOS_AVISO_ACTIVO = 'S' (y AVISO_DESDE vacio o anterior a la fecha de pago)
--     para que envie el aviso. En pruebas el aviso va a los correos demo (AppSettings:EmailsDemo).
-- =====================================================================

-- PASO 1: ver como estan hoy ------------------------------------------
SELECT p.ID_PRODUCCION, p.SERIE || '-' || p.NUMERO AS COMPROBANTE, p.ESTADO, p.PAGO_ESTADO,
       p.PAGO_FECHA, p.PAGO_MONTO_PAGADO, p.PAGO_FECHA_NOTIFICACION,
       op.ID_ORDEN_PAGO, op.NUMERO_ORDEN_PAGO, op.ESTADO AS ESTADO_ORDEN
  FROM SHM_PRODUCCION p
  LEFT JOIN SHM_ORDEN_PAGO_PRODUCCION opp ON opp.ID_PRODUCCION = p.ID_PRODUCCION AND opp.ACTIVO = 1
  LEFT JOIN SHM_ORDEN_PAGO op             ON op.ID_ORDEN_PAGO = opp.ID_ORDEN_PAGO
 WHERE p.ID_PRODUCCION IN (206)            -- <== IDS A REVERTIR (ej.: 206, 207)
 ORDER BY p.ID_PRODUCCION;

-- PASO 2: revertir ------------------------------------------------------
-- 2.1 Ordenes de pago: de PAGADO a APROBADO
UPDATE SHM_ORDEN_PAGO
   SET ESTADO = 'APROBADO', ID_MODIFICADOR = 1, FECHA_MODIFICACION = SYSDATE
 WHERE ESTADO = 'PAGADO'
   AND ID_ORDEN_PAGO IN (SELECT opp.ID_ORDEN_PAGO
                           FROM SHM_ORDEN_PAGO_PRODUCCION opp
                          WHERE opp.ACTIVO = 1
                            AND opp.ID_PRODUCCION IN (206));   -- <== IDS A REVERTIR

-- 2.2 Facturas: estado y datos de pago
UPDATE SHM_PRODUCCION
   SET ESTADO = 'FACTURA_ORDEN_PAGO',
       PAGO_ESTADO = NULL,
       PAGO_FECHA = NULL,
       PAGO_BANCO = NULL,
       PAGO_CUENTA_DEPOSITO = NULL,
       PAGO_NUMERO_OPERACION = NULL,
       PAGO_MONTO_PAGADO = NULL,
       PAGO_FECHA_NOTIFICACION = NULL,
       ID_MODIFICADOR = 1, FECHA_MODIFICACION = SYSDATE
 WHERE ID_PRODUCCION IN (206)              -- <== IDS A REVERTIR
   AND ESTADO = 'FACTURA_PAGADA';

-- 2.3 Bitacora: desactivar las entradas del pago (facturas y sus ordenes)
UPDATE SHM_BITACORA
   SET ACTIVO = 0, ID_MODIFICADOR = 1, FECHA_MODIFICACION = SYSDATE
 WHERE ACTIVO = 1
   AND ((ENTIDAD = 'SHM_PRODUCCION'
         AND ID_ENTIDAD IN (206)           -- <== IDS A REVERTIR
         AND ACCION IN ('ACTUALIZAR_ESTADO_PAGO', 'FACTURA_PAGADA', 'AVISO_PAGO'))
     OR (ENTIDAD = 'SHM_ORDEN_PAGO'
         AND ACCION = 'ORDEN_PAGADA'
         AND ID_ENTIDAD IN (SELECT opp.ID_ORDEN_PAGO
                              FROM SHM_ORDEN_PAGO_PRODUCCION opp
                             WHERE opp.ACTIVO = 1
                               AND opp.ID_PRODUCCION IN (206))));  -- <== IDS A REVERTIR

-- Revisar las "filas actualizadas" y luego:  COMMIT;   (o ROLLBACK;)

-- PASO 3: verificar -----------------------------------------------------
SELECT p.ID_PRODUCCION, p.ESTADO, p.PAGO_ESTADO, p.PAGO_FECHA_NOTIFICACION, op.ESTADO AS ESTADO_ORDEN
  FROM SHM_PRODUCCION p
  LEFT JOIN SHM_ORDEN_PAGO_PRODUCCION opp ON opp.ID_PRODUCCION = p.ID_PRODUCCION AND opp.ACTIVO = 1
  LEFT JOIN SHM_ORDEN_PAGO op             ON op.ID_ORDEN_PAGO = opp.ID_ORDEN_PAGO
 WHERE p.ID_PRODUCCION IN (206)            -- <== IDS A REVERTIR
 ORDER BY p.ID_PRODUCCION;
-- Esperado: ESTADO = FACTURA_ORDEN_PAGO, PAGO_ESTADO y PAGO_FECHA_NOTIFICACION vacios, ESTADO_ORDEN = APROBADO.
