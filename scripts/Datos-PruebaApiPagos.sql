-- Obtener datos para probar el API de pagos con docs/requerimientos/08_api_pagos/pruebas_api_pagos.http
-- SOLO CONSULTAS: no modifica nada.
--
--   CONSULTA 1: facturas listas para pagar (FACTURA_ORDEN_PAGO con orden APROBADO)
--   CONSULTA 2: genera las lineas de variables de UNA factura. Copiarlas y reemplazar
--               el bloque "Datos de la factura de prueba" del archivo .http
--   CONSULTA 3: si la 1 no devuelve filas, muestra en que estado estan las facturas
--
-- Los descuentos del ejemplo se calculan segun la factura: 5% y 2% del importe, mas la detraccion.
--
-- AUTHOR: ADG Antonio
-- CREATED: 2026-12-05

-- =============================================================================
-- CONSULTA 1 - Facturas disponibles
-- =============================================================================
SELECT p.ID_PRODUCCION, s.NOMBRE AS SEDE, e.RAZON_SOCIAL, p.TIPO_COMPROBANTE,
       p.SERIE || '-' || p.NUMERO AS COMPROBANTE, p.MTO_TOTAL, p.MTO_DETRACCION, op.NUMERO_ORDEN_PAGO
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
-- CONSULTA 2 - Variables para el .http
-- ID_PRODUCCION = 0 toma la factura disponible mas reciente; o poner uno de la consulta 1
-- =============================================================================
DEFINE ID_PRODUCCION = 0

WITH base AS (
    SELECT p.ID_PRODUCCION,
           s.CODIGO               AS COD_SEDE,
           e.CODIGO_ENTIDAD       AS COD_ENTIDAD,
           p.TIPO_ENTIDAD_MEDICA  AS TIPO_ENTIDAD,
           p.CODIGO_LIQUIDACION   AS COD_LIQ,
           p.NUMERO_LIQUIDACION   AS NUM_LIQ,
           CASE WHEN TRIM(p.TIPO_COMPROBANTE) IN ('22', '02') THEN 'RH' ELSE 'FA' END
             || '-' || TRIM(p.SERIE) || '-' || TRIM(p.NUMERO) AS COMPROBANTE,
           -- Importe sobre el que se descuenta: factura = total; recibo = monto - renta
           CASE WHEN TRIM(p.TIPO_COMPROBANTE) IN ('22', '02')
                THEN NVL(p.MTO_SUBTOTAL, 0) - NVL(p.MTO_RENTA, 0)
                ELSE NVL(p.MTO_TOTAL, 0) END AS IMPORTE,
           CASE WHEN TRIM(p.TIPO_COMPROBANTE) IN ('22', '02') THEN 0
                ELSE ROUND(NVL(p.MTO_DETRACCION, 0)) END AS DETRACCION,
           NVL((SELECT MAX(b.NOMBRE_BANCO) KEEP (DENSE_RANK FIRST ORDER BY c.ID_CUENTA_BANCO)
                  FROM SHM_ENTIDAD_CUENTA_BANCO c
                  JOIN SHM_BANCO b ON b.ID_BANCO = c.ID_BANCO
                 WHERE c.ID_ENTIDAD_MEDICA = p.ID_ENTIDAD_MEDICA AND c.ACTIVO = 1), 'BANCO DE PRUEBA') AS BANCO,
           NVL((SELECT MAX(c.CUENTA_CORRIENTE) KEEP (DENSE_RANK FIRST ORDER BY c.ID_CUENTA_BANCO)
                  FROM SHM_ENTIDAD_CUENTA_BANCO c
                 WHERE c.ID_ENTIDAD_MEDICA = p.ID_ENTIDAD_MEDICA AND c.ACTIVO = 1), '19100000000000') AS CUENTA
      FROM SHM_PRODUCCION p
      JOIN SHM_SEDE s                    ON s.ID_SEDE = p.ID_SEDE
      JOIN SHM_ENTIDAD_MEDICA e          ON e.ID_ENTIDAD_MEDICA = p.ID_ENTIDAD_MEDICA
      JOIN SHM_ORDEN_PAGO_PRODUCCION opp ON opp.ID_PRODUCCION = p.ID_PRODUCCION AND opp.ACTIVO = 1
      JOIN SHM_ORDEN_PAGO op             ON op.ID_ORDEN_PAGO = opp.ID_ORDEN_PAGO AND op.ACTIVO = 1
     WHERE p.ACTIVO = 1
       AND p.ESTADO = 'FACTURA_ORDEN_PAGO'
       AND op.ESTADO = 'APROBADO'
       AND (&ID_PRODUCCION = 0 OR p.ID_PRODUCCION = &ID_PRODUCCION)
     ORDER BY p.ID_PRODUCCION DESC
),
una AS (
    SELECT b.*, ROUND(IMPORTE * 0.05, 2) AS DSCTO1, ROUND(IMPORTE * 0.02, 2) AS DSCTO2
      FROM (SELECT * FROM base WHERE ROWNUM = 1) b
),
calc AS (
    SELECT u.*,
           DSCTO1 + DSCTO2 + DETRACCION                AS DSCTO_TOTAL,
           IMPORTE - (DSCTO1 + DSCTO2 + DETRACCION)    AS PAGO,
           DSCTO2 + DETRACCION                         AS DSCTO_TOTAL2,
           IMPORTE - (DSCTO2 + DETRACCION)             AS PAGO2
      FROM una u
),
n AS (SELECT LEVEL AS N FROM DUAL CONNECT BY LEVEL <= 17)
SELECT CASE n.N
       WHEN 1  THEN '@codSede = '         || COD_SEDE
       WHEN 2  THEN '@codEntidad = '      || COD_ENTIDAD
       WHEN 3  THEN '@tipoEntidad = '     || TIPO_ENTIDAD
       WHEN 4  THEN '@codLiquidacion = '  || COD_LIQ
       WHEN 5  THEN '@numLiquidacion = '  || NUM_LIQ
       WHEN 6  THEN '@comprobante = '     || COMPROBANTE
       WHEN 7  THEN '@fecha = '           || TO_CHAR(SYSDATE, 'DD/MM/YYYY')
       WHEN 8  THEN '@banco = '           || BANCO
       WHEN 9  THEN '@cuenta = '          || CUENTA
       WHEN 10 THEN '@dscto1 = '          || TO_CHAR(DSCTO1,       'FM999999999990.00', 'NLS_NUMERIC_CHARACTERS=''.,''')
       WHEN 11 THEN '@dscto2 = '          || TO_CHAR(DSCTO2,       'FM999999999990.00', 'NLS_NUMERIC_CHARACTERS=''.,''')
       WHEN 12 THEN '@detraccion = '      || TO_CHAR(DETRACCION,   'FM999999999990.00', 'NLS_NUMERIC_CHARACTERS=''.,''')
       WHEN 13 THEN '@mtoDescuento = '    || TO_CHAR(DSCTO_TOTAL,  'FM999999999990.00', 'NLS_NUMERIC_CHARACTERS=''.,''')
       WHEN 14 THEN '@mtoPago = '         || TO_CHAR(PAGO,         'FM999999999990.00', 'NLS_NUMERIC_CHARACTERS=''.,''')
       WHEN 15 THEN '@mtoDescuento2 = '   || TO_CHAR(DSCTO_TOTAL2, 'FM999999999990.00', 'NLS_NUMERIC_CHARACTERS=''.,''')
       WHEN 16 THEN '@mtoPago2 = '        || TO_CHAR(PAGO2,        'FM999999999990.00', 'NLS_NUMERIC_CHARACTERS=''.,''')
       WHEN 17 THEN '# ID_PRODUCCION = '  || ID_PRODUCCION
       END AS LINEA
  FROM calc CROSS JOIN n
 ORDER BY n.N;

-- =============================================================================
-- CONSULTA 3 - Si la consulta 1 no devuelve filas: estados de facturas y ordenes
-- =============================================================================
SELECT p.ESTADO AS ESTADO_FACTURA, op.ESTADO AS ESTADO_ORDEN, COUNT(1) AS CANTIDAD
  FROM SHM_PRODUCCION p
  LEFT JOIN SHM_ORDEN_PAGO_PRODUCCION opp ON opp.ID_PRODUCCION = p.ID_PRODUCCION AND opp.ACTIVO = 1
  LEFT JOIN SHM_ORDEN_PAGO op             ON op.ID_ORDEN_PAGO = opp.ID_ORDEN_PAGO AND op.ACTIVO = 1
 WHERE p.ACTIVO = 1
   AND p.ESTADO LIKE 'FACTURA%'
 GROUP BY p.ESTADO, op.ESTADO
 ORDER BY 1, 2;
