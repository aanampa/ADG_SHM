--------------------------------------------------------------------------------
-- Fix: completar los estados y la bitacora de una produccion que YA FUE PAGADA
--
-- Deja la produccion como Req 07 (opcion A):
--   1. Factura  -> ESTADO = FACTURA_PAGADA            (si estaba en FACTURA_ORDEN_PAGO)
--   2. Bitacora de la factura: FACTURA_PAGADA y ACTUALIZAR_ESTADO_PAGO (solo si faltan)
--   3. Orden    -> ESTADO = PAGADO                    (solo si TODAS sus facturas quedaron pagadas)
--   4. Bitacora de la orden: ORDEN_PAGADA             (solo si falta)
--
-- Es repetible: no duplica bitacora ni vuelve a cambiar estados ya correctos.
-- Los registros de bitacora se guardan con usuario 0 (el portal muestra "Sistema").
--
-- INSTRUCCIONES
--   1. Conectar como shm_dev. Activar la salida (SQL*Plus: SET SERVEROUTPUT ON;
--      SQL Developer: menu Ver > Salida de DBMS y activar la conexion).
--   2. Ejecutar el PASO 1 (solo consulta) y revisar.
--   3. Cambiar v_id_produccion (y v_forzar si hace falta) y ejecutar el PASO 2.
--      El bloque NO hace COMMIT: revisar el mensaje y luego ejecutar COMMIT o ROLLBACK.
--   4. Verificar con el PASO 3.
--
-- AUTHOR: ADG Antonio
-- CREATED: 2026-11-21
--------------------------------------------------------------------------------

-- =============================================================================
-- PASO 1 - Estado actual (solo consulta). Cambiar 206 por el ID_PRODUCCION
-- =============================================================================

-- 1.1 La factura
SELECT p.ID_PRODUCCION, p.TIPO_COMPROBANTE, p.SERIE, p.NUMERO, p.ESTADO,
       p.PAGO_ESTADO, p.PAGO_FECHA, p.PAGO_NUMERO_OPERACION, p.PAGO_BANCO,
       p.PAGO_MONTO_PAGADO
  FROM SHM_PRODUCCION p
 WHERE p.ID_PRODUCCION = 206;

-- 1.2 Su orden de pago y cuantas facturas de la orden NO estan pagadas
SELECT op.ID_ORDEN_PAGO, op.NUMERO_ORDEN_PAGO, op.ESTADO AS ESTADO_ORDEN,
       (SELECT COUNT(1)
          FROM SHM_ORDEN_PAGO_PRODUCCION x
          JOIN SHM_PRODUCCION px ON px.ID_PRODUCCION = x.ID_PRODUCCION
         WHERE x.ID_ORDEN_PAGO = op.ID_ORDEN_PAGO AND x.ACTIVO = 1 AND px.ACTIVO = 1
           AND px.ESTADO != 'FACTURA_PAGADA') AS FACTURAS_NO_PAGADAS
  FROM SHM_ORDEN_PAGO op
  JOIN SHM_ORDEN_PAGO_PRODUCCION opp ON opp.ID_ORDEN_PAGO = op.ID_ORDEN_PAGO AND opp.ACTIVO = 1
 WHERE opp.ID_PRODUCCION = 206 AND op.ACTIVO = 1;

-- 1.3 Su bitacora actual
SELECT b.ENTIDAD, b.ID_ENTIDAD, b.ACCION, b.DESCRIPCION, b.FECHA_ACCION, b.ID_CREADOR
  FROM SHM_BITACORA b
 WHERE b.ENTIDAD = 'SHM_PRODUCCION' AND b.ID_ENTIDAD = 206 AND b.ACTIVO = 1
 ORDER BY b.FECHA_CREACION;

-- =============================================================================
-- PASO 2 - Correccion (no hace COMMIT)
-- =============================================================================

DECLARE
    v_id_produccion  CONSTANT NUMBER := 206;     -- <-- ID de la produccion
    v_forzar         CONSTANT BOOLEAN := FALSE;  -- TRUE = continuar aunque PAGO_ESTADO no sea PAGADA

    v_p              SHM_PRODUCCION%ROWTYPE;
    v_moneda         SHM_ENTIDAD_CUENTA_BANCO.MONEDA%TYPE;
    v_simbolo        VARCHAR2(5);
    v_partes         VARCHAR2(400);
    v_detalle        VARCHAR2(400);
    v_id_orden       NUMBER;
    v_num_orden      SHM_ORDEN_PAGO.NUMERO_ORDEN_PAGO%TYPE;
    v_estado_orden   SHM_ORDEN_PAGO.ESTADO%TYPE;
    v_no_pagadas     NUMBER;
    v_total          NUMBER;
    v_existe         NUMBER;

    -- Inserta una linea de bitacora (usuario 0 = "Sistema") solo si no existe esa accion para la entidad
    PROCEDURE bitacora(p_entidad VARCHAR2, p_id NUMBER, p_accion VARCHAR2, p_descripcion VARCHAR2) IS
        v_n NUMBER;
    BEGIN
        SELECT COUNT(1) INTO v_n FROM SHM_BITACORA
         WHERE ENTIDAD = p_entidad AND ID_ENTIDAD = p_id AND ACCION = p_accion AND ACTIVO = 1;
        IF v_n > 0 THEN
            DBMS_OUTPUT.PUT_LINE('  Bitacora ' || p_accion || ': ya existia, no se duplica');
        ELSE
            INSERT INTO SHM_BITACORA (ID_BITACORA, ID_ENTIDAD, ENTIDAD, ACCION, DESCRIPCION, FECHA_ACCION,
                                      GUID_REGISTRO, ACTIVO, ID_CREADOR, FECHA_CREACION)
            VALUES (SHM_BITACORA_SEQ.NEXTVAL, p_id, p_entidad, p_accion, SUBSTR(p_descripcion, 1, 500), SYSDATE,
                    SYS_GUID(), 1, 0, SYSDATE);
            DBMS_OUTPUT.PUT_LINE('  Bitacora ' || p_accion || ': registrada -> ' || p_descripcion);
        END IF;
    END;

    FUNCTION monto(p_valor NUMBER) RETURN VARCHAR2 IS
    BEGIN
        RETURN v_simbolo || ' ' || TO_CHAR(p_valor, 'FM999,999,990.00', 'NLS_NUMERIC_CHARACTERS=''.,''');
    END;
BEGIN
    DBMS_OUTPUT.PUT_LINE('Produccion ' || v_id_produccion);

    -- --- Datos de la factura ---
    BEGIN
        SELECT * INTO v_p FROM SHM_PRODUCCION WHERE ID_PRODUCCION = v_id_produccion AND ACTIVO = 1;
    EXCEPTION WHEN NO_DATA_FOUND THEN
        DBMS_OUTPUT.PUT_LINE('  No existe una produccion activa con ese ID. No se hizo nada.');
        RETURN;
    END;

    DBMS_OUTPUT.PUT_LINE('  Estado actual: ' || v_p.ESTADO || ', PAGO_ESTADO: ' || NVL(v_p.PAGO_ESTADO, '(vacio)'));

    IF NOT v_forzar AND (v_p.PAGO_ESTADO IS NULL OR UPPER(TRIM(v_p.PAGO_ESTADO)) NOT IN ('PAGADA', 'PAGADO')) THEN
        DBMS_OUTPUT.PUT_LINE('  PAGO_ESTADO no figura PAGADA: no se hizo nada. Sincronice el pago con SAP o use v_forzar = TRUE.');
        RETURN;
    END IF;

    BEGIN
        SELECT MONEDA INTO v_moneda FROM SHM_ENTIDAD_CUENTA_BANCO WHERE ID_CUENTA_BANCO = v_p.ID_CUENTA_BANCO;
    EXCEPTION WHEN NO_DATA_FOUND THEN v_moneda := NULL;
    END;
    v_simbolo := CASE WHEN UPPER(TRIM(v_moneda)) = 'USD' THEN 'US$' ELSE 'S/' END;

    -- --- 1. Estado de la factura ---
    IF v_p.ESTADO = 'FACTURA_ORDEN_PAGO' THEN
        UPDATE SHM_PRODUCCION
           SET ESTADO = 'FACTURA_PAGADA', ID_MODIFICADOR = 1, FECHA_MODIFICACION = SYSDATE
         WHERE ID_PRODUCCION = v_id_produccion;
        DBMS_OUTPUT.PUT_LINE('  Factura: FACTURA_ORDEN_PAGO -> FACTURA_PAGADA');
    ELSIF v_p.ESTADO = 'FACTURA_PAGADA' THEN
        DBMS_OUTPUT.PUT_LINE('  Factura: ya estaba en FACTURA_PAGADA');
    ELSE
        DBMS_OUTPUT.PUT_LINE('  Factura en estado inesperado (' || v_p.ESTADO || '): no se hizo nada.');
        RETURN;
    END IF;

    -- --- 2. Bitacora de la factura ---
    -- Pago informado por SAP
    IF v_p.PAGO_FECHA IS NOT NULL THEN
        v_detalle := NULL;
        IF v_p.PAGO_NUMERO_OPERACION IS NOT NULL THEN
            v_detalle := UNISTR('operaci\00F3n') || ' ' || TRIM(v_p.PAGO_NUMERO_OPERACION);
        END IF;
        IF v_p.PAGO_BANCO IS NOT NULL THEN
            v_detalle := v_detalle || CASE WHEN v_detalle IS NOT NULL THEN ', ' END || TRIM(v_p.PAGO_BANCO);
        END IF;
        IF v_p.PAGO_MONTO_PAGADO IS NOT NULL THEN
            v_detalle := v_detalle || CASE WHEN v_detalle IS NOT NULL THEN ', ' END || monto(v_p.PAGO_MONTO_PAGADO);
        END IF;
        bitacora('SHM_PRODUCCION', v_id_produccion, 'ACTUALIZAR_ESTADO_PAGO',
                 'Pago informado por SAP: factura pagada el ' || TO_CHAR(v_p.PAGO_FECHA, 'DD/MM/YYYY') ||
                 CASE WHEN v_detalle IS NOT NULL THEN ' (' || v_detalle || ')' END || '.');
    END IF;

    -- Factura pagada
    v_partes := NULL;
    IF v_p.PAGO_FECHA IS NOT NULL THEN
        v_partes := 'Fecha de pago ' || TO_CHAR(v_p.PAGO_FECHA, 'DD/MM/YYYY');
    END IF;
    IF v_p.PAGO_NUMERO_OPERACION IS NOT NULL THEN
        v_partes := v_partes || CASE WHEN v_partes IS NOT NULL THEN ', ' END ||
                    UNISTR('operaci\00F3n') || ' ' || TRIM(v_p.PAGO_NUMERO_OPERACION);
    END IF;
    IF v_p.PAGO_MONTO_PAGADO IS NOT NULL THEN
        v_partes := v_partes || CASE WHEN v_partes IS NOT NULL THEN ', ' END || 'monto ' || monto(v_p.PAGO_MONTO_PAGADO);
    END IF;
    bitacora('SHM_PRODUCCION', v_id_produccion, 'FACTURA_PAGADA',
             CASE WHEN v_partes IS NULL THEN 'Factura registrada como pagada.' ELSE 'Factura pagada. ' || v_partes || '.' END);

    -- --- 3. Orden de pago ---
    BEGIN
        SELECT ID_ORDEN_PAGO, NUMERO_ORDEN_PAGO, ESTADO
          INTO v_id_orden, v_num_orden, v_estado_orden
          FROM (SELECT op.ID_ORDEN_PAGO, op.NUMERO_ORDEN_PAGO, op.ESTADO
                  FROM SHM_ORDEN_PAGO op
                  JOIN SHM_ORDEN_PAGO_PRODUCCION opp ON opp.ID_ORDEN_PAGO = op.ID_ORDEN_PAGO AND opp.ACTIVO = 1
                 WHERE opp.ID_PRODUCCION = v_id_produccion AND op.ACTIVO = 1
                 ORDER BY op.ID_ORDEN_PAGO DESC)
         WHERE ROWNUM = 1;
    EXCEPTION WHEN NO_DATA_FOUND THEN
        DBMS_OUTPUT.PUT_LINE('  La factura no pertenece a ninguna orden de pago activa.');
        RETURN;
    END;

    SELECT COUNT(1) INTO v_no_pagadas
      FROM SHM_ORDEN_PAGO_PRODUCCION x
      JOIN SHM_PRODUCCION px ON px.ID_PRODUCCION = x.ID_PRODUCCION
     WHERE x.ID_ORDEN_PAGO = v_id_orden AND x.ACTIVO = 1 AND px.ACTIVO = 1
       AND px.ESTADO != 'FACTURA_PAGADA';

    SELECT COUNT(1) INTO v_total
      FROM SHM_ORDEN_PAGO_PRODUCCION x
      JOIN SHM_PRODUCCION px ON px.ID_PRODUCCION = x.ID_PRODUCCION
     WHERE x.ID_ORDEN_PAGO = v_id_orden AND x.ACTIVO = 1 AND px.ACTIVO = 1;

    DBMS_OUTPUT.PUT_LINE('  Orden ' || v_num_orden || ' (estado ' || v_estado_orden || '): ' ||
                         v_no_pagadas || ' de ' || v_total || ' facturas sin pagar');

    IF v_no_pagadas > 0 THEN
        DBMS_OUTPUT.PUT_LINE('  La orden sigue en ' || v_estado_orden || ' hasta que se paguen las demas facturas.');
    ELSIF v_estado_orden = 'APROBADO' THEN
        UPDATE SHM_ORDEN_PAGO
           SET ESTADO = 'PAGADO', ID_MODIFICADOR = 1, FECHA_MODIFICACION = SYSDATE
         WHERE ID_ORDEN_PAGO = v_id_orden;
        DBMS_OUTPUT.PUT_LINE('  Orden: APROBADO -> PAGADO');
        bitacora('SHM_ORDEN_PAGO', v_id_orden, 'ORDEN_PAGADA',
                 CASE WHEN v_total = 1 THEN 'Orden de pago pagada: la factura fue registrada como pagada.'
                      ELSE 'Orden de pago pagada: las ' || v_total || ' facturas fueron registradas como pagadas.' END);
    ELSIF v_estado_orden = 'PAGADO' THEN
        DBMS_OUTPUT.PUT_LINE('  La orden ya estaba en PAGADO.');
        bitacora('SHM_ORDEN_PAGO', v_id_orden, 'ORDEN_PAGADA',
                 CASE WHEN v_total = 1 THEN 'Orden de pago pagada: la factura fue registrada como pagada.'
                      ELSE 'Orden de pago pagada: las ' || v_total || ' facturas fueron registradas como pagadas.' END);
    ELSE
        DBMS_OUTPUT.PUT_LINE('  Orden en estado inesperado (' || v_estado_orden || '): no se cambio.');
    END IF;

    DBMS_OUTPUT.PUT_LINE('Listo. Revise lo anterior y ejecute COMMIT (o ROLLBACK para deshacer).');
END;
/

-- COMMIT;
-- ROLLBACK;

-- =============================================================================
-- PASO 3 - Verificacion (despues del COMMIT)
-- =============================================================================

SELECT p.ID_PRODUCCION, p.ESTADO, p.PAGO_ESTADO, p.PAGO_FECHA, p.PAGO_MONTO_PAGADO
  FROM SHM_PRODUCCION p WHERE p.ID_PRODUCCION = 206;

SELECT b.ENTIDAD, b.ID_ENTIDAD, b.ACCION, b.DESCRIPCION, b.ID_CREADOR
  FROM SHM_BITACORA b
 WHERE b.ACTIVO = 1
   AND ((b.ENTIDAD = 'SHM_PRODUCCION' AND b.ID_ENTIDAD = 206)
        OR (b.ENTIDAD = 'SHM_ORDEN_PAGO' AND b.ID_ENTIDAD IN
              (SELECT opp.ID_ORDEN_PAGO FROM SHM_ORDEN_PAGO_PRODUCCION opp WHERE opp.ID_PRODUCCION = 206)))
 ORDER BY b.FECHA_CREACION;
