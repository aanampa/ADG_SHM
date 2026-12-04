--------------------------------------------------------------------------------
-- Simular el pago de una factura como si lo hubiera informado HHMM por el API (Req 08)
-- SOLO PARA DESARROLLO O PRUEBAS. NO EJECUTAR EN PRODUCCION.
--
-- Hace lo mismo que POST /api/ProduccionInterface/pagos para UNA factura:
--   1. Guarda los datos del pago en SHM_PRODUCCION (PAGO_*) y la pasa a FACTURA_PAGADA
--   2. Reemplaza sus lineas en SHM_PRODUCCION_PAGO_DESCUENTO
--   3. Registra la bitacora (usuario 0 = "Sistema", sin importes)
--   4. Si todas las facturas de la orden quedan pagadas, pasa la orden a PAGADO
--
-- OJO: despues del COMMIT, si SINCRONIZACION_PAGOS_ACTIVO y AVISO_ACTIVO estan en 'S',
--      el servicio de pagos ENVIA EL CORREO (fuera de PROD, a AppSettings:EmailsDemo).
--
-- INSTRUCCIONES (SQL*Plus o SQL Developer con F5)
--   1. Conectar como shm_dev. Requiere el parche db/parches/patch_20261202_pago_hhmm.sql
--   2. Ejecutar el PASO 1 y elegir una factura
--   3. Poner su ID_PRODUCCION en el DEFINE y, si se quiere, cambiar los datos del pago
--   4. Ejecutar el PASO 2. NO hace COMMIT: revisar el mensaje y ejecutar COMMIT o ROLLBACK
--   5. Verificar con el PASO 3
--
-- AUTHOR: ADG Antonio
-- CREATED: 2026-12-03
--------------------------------------------------------------------------------

-- =============================================================================
-- PASO 1 - Facturas en una orden de pago APROBADA (solo consulta)
-- =============================================================================
SELECT p.ID_PRODUCCION, s.NOMBRE AS SEDE, e.RAZON_SOCIAL, p.TIPO_COMPROBANTE,
       p.SERIE || '-' || p.NUMERO AS COMPROBANTE, p.MTO_SUBTOTAL, p.MTO_IGV, p.MTO_RENTA,
       p.MTO_TOTAL, p.MTO_DETRACCION, op.NUMERO_ORDEN_PAGO
  FROM SHM_PRODUCCION p
  JOIN SHM_SEDE s                    ON s.ID_SEDE = p.ID_SEDE
  JOIN SHM_ENTIDAD_MEDICA e          ON e.ID_ENTIDAD_MEDICA = p.ID_ENTIDAD_MEDICA
  JOIN SHM_ORDEN_PAGO_PRODUCCION opp ON opp.ID_PRODUCCION = p.ID_PRODUCCION AND opp.ACTIVO = 1
  JOIN SHM_ORDEN_PAGO op             ON op.ID_ORDEN_PAGO = opp.ID_ORDEN_PAGO AND op.ACTIVO = 1
 WHERE p.ACTIVO = 1
   AND p.ESTADO = 'FACTURA_ORDEN_PAGO'
   AND op.ESTADO = 'APROBADO'
 ORDER BY p.ID_PRODUCCION DESC;

-- =============================================================================
-- PASO 2 - Simulacion del pago (no hace COMMIT)
-- =============================================================================
DEFINE ID_PRODUCCION = 0

SET SERVEROUTPUT ON

DECLARE
    v_id               CONSTANT NUMBER        := &ID_PRODUCCION;

    -- Datos del pago (lo que enviaria HHMM)
    v_fecha            CONSTANT DATE          := TRUNC(SYSDATE);
    v_operacion        CONSTANT VARCHAR2(50)  := '0000001';
    v_banco            CONSTANT VARCHAR2(120) := 'BANCO DE CREDITO DEL PERU';   -- descripcionBanco
    v_cuenta           CONSTANT VARCHAR2(120) := '19100000000000';              -- numeroDeposito
    v_num_retencion    CONSTANT VARCHAR2(50)  := NULL;
    v_mto_retencion    CONSTANT NUMBER        := 0;
    v_dscto_1          CONSTANT NUMBER        := 118.00;   -- 0 = no se agrega la linea
    v_dscto_2          CONSTANT NUMBER        := 50.00;    -- 0 = no se agrega la linea

    -- TRUE = volver a enviar el correo aunque ya se haya avisado
    v_reenviar_aviso   CONSTANT BOOLEAN       := FALSE;

    v_estado           SHM_PRODUCCION.ESTADO%TYPE;
    v_tipo             SHM_PRODUCCION.TIPO_COMPROBANTE%TYPE;
    v_subtotal         NUMBER;
    v_renta            NUMBER;
    v_total            NUMBER;
    v_detraccion       NUMBER;
    v_es_recibo        BOOLEAN;
    v_total_dscto      NUMBER;
    v_pagado           NUMBER;
    v_id_orden         NUMBER;
    v_estado_orden     SHM_ORDEN_PAGO.ESTADO%TYPE;
    v_pendientes       NUMBER;
    v_orden            NUMBER := 0;

    PROCEDURE linea(p_tipo VARCHAR2, p_desc VARCHAR2, p_monto NUMBER, p_doc VARCHAR2) IS
    BEGIN
        IF NVL(p_monto, 0) <= 0 THEN RETURN; END IF;
        v_orden := v_orden + 1;
        INSERT INTO SHM_PRODUCCION_PAGO_DESCUENTO (
            ID_PRODUCCION_PAGO_DESCUENTO, ID_PRODUCCION, ORDEN, TIPO_DESCUENTO, DESCRIPCION_DESCUENTO,
            MTO_ITEM, NUMERO_DOCUMENTO, GUID_REGISTRO, ACTIVO, ID_CREADOR, FECHA_CREACION)
        VALUES (
            SHM_PRODUCCION_PAGO_DSCTO_SEQ.NEXTVAL, v_id, v_orden, p_tipo, p_desc,
            p_monto, p_doc, SYS_GUID(), 1, 1, SYSDATE);
    END;

    PROCEDURE bitacora(p_entidad VARCHAR2, p_id NUMBER, p_accion VARCHAR2, p_texto VARCHAR2) IS
    BEGIN
        INSERT INTO SHM_BITACORA (
            ID_BITACORA, ENTIDAD, ID_ENTIDAD, ACCION, DESCRIPCION, FECHA_ACCION,
            GUID_REGISTRO, ACTIVO, ID_CREADOR, FECHA_CREACION)
        VALUES (
            SHM_BITACORA_SEQ.NEXTVAL, p_entidad, p_id, p_accion, p_texto, SYSDATE,
            SYS_GUID(), 1, 0, SYSDATE);
    END;
BEGIN
    SELECT ESTADO, TIPO_COMPROBANTE, NVL(MTO_SUBTOTAL, 0), NVL(MTO_RENTA, 0), NVL(MTO_TOTAL, 0), NVL(MTO_DETRACCION, 0)
      INTO v_estado, v_tipo, v_subtotal, v_renta, v_total, v_detraccion
      FROM SHM_PRODUCCION
     WHERE ID_PRODUCCION = v_id AND ACTIVO = 1
       FOR UPDATE;

    IF v_estado NOT IN ('FACTURA_ORDEN_PAGO', 'FACTURA_PAGADA') THEN
        RAISE_APPLICATION_ERROR(-20001, 'La factura esta en estado ' || v_estado || '; no admite registro de pago');
    END IF;

    SELECT MAX(op.ID_ORDEN_PAGO)
      INTO v_id_orden
      FROM SHM_ORDEN_PAGO_PRODUCCION opp
      JOIN SHM_ORDEN_PAGO op ON op.ID_ORDEN_PAGO = opp.ID_ORDEN_PAGO
     WHERE opp.ID_PRODUCCION = v_id AND opp.ACTIVO = 1 AND op.ACTIVO = 1
       AND op.ESTADO IN ('APROBADO', 'PAGADO');

    IF v_estado = 'FACTURA_ORDEN_PAGO' AND v_id_orden IS NULL THEN
        RAISE_APPLICATION_ERROR(-20002, 'La orden de pago de la factura no esta aprobada');
    END IF;

    -- Importes: factura = total - descuentos - retencion; recibo = monto - renta - descuentos.
    -- La detraccion viaja como una linea mas de los descuentos (tipo DT), redondeada a entero.
    v_es_recibo := TRIM(v_tipo) IN ('22', '02');
    IF v_es_recibo THEN
        v_detraccion := 0;
    ELSE
        v_detraccion := ROUND(v_detraccion);
    END IF;

    v_total_dscto := GREATEST(v_dscto_1, 0) + GREATEST(v_dscto_2, 0) + v_detraccion;

    IF v_es_recibo THEN
        v_pagado := v_subtotal - v_renta - v_total_dscto;
    ELSE
        v_pagado := v_total - v_total_dscto - v_mto_retencion;
    END IF;

    IF v_pagado < 0 THEN
        RAISE_APPLICATION_ERROR(-20003, 'Los descuentos (' || v_total_dscto || ') superan el importe de la factura');
    END IF;

    UPDATE SHM_PRODUCCION
       SET PAGO_ESTADO           = 'PAGADO',
           PAGO_FLG_ESTADO       = 6,
           PAGO_FECHA            = v_fecha,
           PAGO_NUMERO_OPERACION = v_operacion,
           PAGO_BANCO            = v_banco,
           PAGO_CUENTA_DEPOSITO  = v_cuenta,
           PAGO_MONTO_PAGADO     = v_pagado,
           PAGO_NUMERO_RETENCION = v_num_retencion,
           PAGO_MONTO_RETENCION  = v_mto_retencion,
           PAGO_MONTO_DESCUENTO  = v_total_dscto,
           ESTADO                = 'FACTURA_PAGADA',
           ID_MODIFICADOR        = 1,
           FECHA_MODIFICACION    = SYSDATE
     WHERE ID_PRODUCCION = v_id;

    IF v_reenviar_aviso THEN
        UPDATE SHM_PRODUCCION SET PAGO_FECHA_NOTIFICACION = NULL WHERE ID_PRODUCCION = v_id;
    END IF;

    UPDATE SHM_PRODUCCION_PAGO_DESCUENTO
       SET ACTIVO = 0, ID_MODIFICADOR = 1, FECHA_MODIFICACION = SYSDATE
     WHERE ID_PRODUCCION = v_id AND ACTIVO = 1;

    linea('Dscto', UNISTR('Descuentos de HHMM - Detracci\00F3n Deudor'), v_dscto_1, 'Dscto-650-0008799');
    linea('Dscto', 'Descuentos de HHMM - Factura de Venta', v_dscto_2, 'Dscto-650-0008799');
    linea('DT',    'DETRACCION BANCARIA',                   v_detraccion, 'DT--');

    bitacora('SHM_PRODUCCION', v_id, 'PAGO_HHMM_REGISTRADO',
             'Pago informado por HHMM: factura pagada el ' || TO_CHAR(v_fecha, 'DD/MM/YYYY') ||
             UNISTR(' (operaci\00F3n ') || v_operacion || ').');

    IF v_estado = 'FACTURA_ORDEN_PAGO' THEN
        bitacora('SHM_PRODUCCION', v_id, 'FACTURA_PAGADA',
                 'Factura pagada. Fecha de pago ' || TO_CHAR(v_fecha, 'DD/MM/YYYY') || UNISTR(', operaci\00F3n ') || v_operacion || '.');
    END IF;

    IF v_id_orden IS NOT NULL THEN
        SELECT ESTADO INTO v_estado_orden FROM SHM_ORDEN_PAGO WHERE ID_ORDEN_PAGO = v_id_orden;

        SELECT COUNT(1) INTO v_pendientes
          FROM SHM_ORDEN_PAGO_PRODUCCION opp
          JOIN SHM_PRODUCCION p ON p.ID_PRODUCCION = opp.ID_PRODUCCION
         WHERE opp.ID_ORDEN_PAGO = v_id_orden AND opp.ACTIVO = 1 AND p.ACTIVO = 1
           AND p.ESTADO != 'FACTURA_PAGADA';

        IF v_estado_orden = 'APROBADO' AND v_pendientes = 0 THEN
            UPDATE SHM_ORDEN_PAGO
               SET ESTADO = 'PAGADO', ID_MODIFICADOR = 1, FECHA_MODIFICACION = SYSDATE
             WHERE ID_ORDEN_PAGO = v_id_orden;
            bitacora('SHM_ORDEN_PAGO', v_id_orden, 'ORDEN_PAGADA', UNISTR('Orden de pago pagada: todas sus facturas est\00E1n pagadas.'));
            DBMS_OUTPUT.PUT_LINE('La orden ' || v_id_orden || ' paso a PAGADO');
        ELSE
            DBMS_OUTPUT.PUT_LINE('Orden ' || v_id_orden || ': ' || v_estado_orden || ', facturas sin pagar: ' || v_pendientes);
        END IF;
    END IF;

    DBMS_OUTPUT.PUT_LINE('Factura ' || v_id || ' pagada. Descuentos: ' || v_total_dscto || ' (' || v_orden ||
                         ' lineas). Monto pagado: ' || v_pagado);
    DBMS_OUTPUT.PUT_LINE('Revisar y ejecutar COMMIT; o ROLLBACK;');
EXCEPTION
    WHEN NO_DATA_FOUND THEN
        RAISE_APPLICATION_ERROR(-20000, 'No existe la produccion activa ' || v_id);
END;
/

-- =============================================================================
-- PASO 3 - Verificacion
-- =============================================================================
SELECT ID_PRODUCCION, ESTADO, PAGO_ESTADO, PAGO_FLG_ESTADO, PAGO_FECHA, PAGO_NUMERO_OPERACION,
       PAGO_BANCO, PAGO_CUENTA_DEPOSITO, PAGO_MONTO_PAGADO, PAGO_MONTO_DESCUENTO,
       PAGO_MONTO_RETENCION, PAGO_FECHA_NOTIFICACION
  FROM SHM_PRODUCCION
 WHERE ID_PRODUCCION = &ID_PRODUCCION;

SELECT ORDEN, TIPO_DESCUENTO, DESCRIPCION_DESCUENTO, MTO_ITEM, NUMERO_DOCUMENTO
  FROM SHM_PRODUCCION_PAGO_DESCUENTO
 WHERE ID_PRODUCCION = &ID_PRODUCCION AND ACTIVO = 1
 ORDER BY ORDEN;

-- =============================================================================
-- PASO 4 (OPCIONAL) - Deshacer la simulacion despues de un COMMIT
-- Esta comentado para que no se ejecute junto con el resto. Copiarlo sin los /* */.
-- =============================================================================
/*
UPDATE SHM_ORDEN_PAGO
   SET ESTADO = 'APROBADO', ID_MODIFICADOR = 1, FECHA_MODIFICACION = SYSDATE
 WHERE ESTADO = 'PAGADO'
   AND ID_ORDEN_PAGO IN (SELECT ID_ORDEN_PAGO FROM SHM_ORDEN_PAGO_PRODUCCION
                          WHERE ACTIVO = 1 AND ID_PRODUCCION = &ID_PRODUCCION);

UPDATE SHM_PRODUCCION
   SET ESTADO = 'FACTURA_ORDEN_PAGO', PAGO_ESTADO = NULL, PAGO_FLG_ESTADO = NULL, PAGO_FECHA = NULL,
       PAGO_NUMERO_OPERACION = NULL, PAGO_BANCO = NULL, PAGO_CUENTA_DEPOSITO = NULL,
       PAGO_MONTO_PAGADO = NULL, PAGO_NUMERO_RETENCION = NULL, PAGO_MONTO_RETENCION = NULL,
       PAGO_MONTO_DESCUENTO = NULL, PAGO_FECHA_NOTIFICACION = NULL,
       ID_MODIFICADOR = 1, FECHA_MODIFICACION = SYSDATE
 WHERE ID_PRODUCCION = &ID_PRODUCCION;

UPDATE SHM_PRODUCCION_PAGO_DESCUENTO
   SET ACTIVO = 0, ID_MODIFICADOR = 1, FECHA_MODIFICACION = SYSDATE
 WHERE ID_PRODUCCION = &ID_PRODUCCION AND ACTIVO = 1;

UPDATE SHM_BITACORA
   SET ACTIVO = 0, ID_MODIFICADOR = 1, FECHA_MODIFICACION = SYSDATE
 WHERE ACTIVO = 1
   AND ((ENTIDAD = 'SHM_PRODUCCION' AND ID_ENTIDAD = &ID_PRODUCCION
         AND ACCION IN ('PAGO_HHMM_REGISTRADO', 'PAGO_HHMM_ACTUALIZADO', 'FACTURA_PAGADA', 'AVISO_PAGO'))
     OR (ENTIDAD = 'SHM_ORDEN_PAGO' AND ACCION = 'ORDEN_PAGADA'
         AND ID_ENTIDAD IN (SELECT ID_ORDEN_PAGO FROM SHM_ORDEN_PAGO_PRODUCCION
                             WHERE ACTIVO = 1 AND ID_PRODUCCION = &ID_PRODUCCION)));

-- Revisar las filas actualizadas y ejecutar COMMIT; o ROLLBACK;
*/
