-- =============================================================================
-- PARCHE: Datos del pago informados por HHMM y detalle de descuentos (Req 08)
-- =============================================================================
-- Descripcion : Agrega a SHM_PRODUCCION 4 columnas del pago que informa HHMM y crea la tabla
--               SHM_PRODUCCION_PAGO_DESCUENTO (varias lineas de descuento por factura).
--               Se reutilizan PAGO_ESTADO, PAGO_FECHA, PAGO_NUMERO_OPERACION,
--               PAGO_BANCO (banco de la cuenta de la compania), PAGO_CUENTA_DEPOSITO (cuenta de la
--               compania donde se pago), PAGO_MONTO_PAGADO y PAGO_FECHA_NOTIFICACION.
--               Ver docs/requerimientos/08_api_pagos/
-- Autor       : ADG Antonio
-- Fecha       : 2026-12-02
-- Ambiente    : Todos
-- Base        : XEPDB1 / usuario shm_dev
-- Impacto     : Columnas NULL sin DEFAULT. No modifica datos existentes.
-- =============================================================================
-- INSTRUCCIONES DE APLICACION
--   1. Conectar como shm_dev al ambiente correspondiente
--   2. Ejecutar el script completo (una sola vez; al repetirlo ignorar ORA-01430
--      "la columna ya existe" y ORA-00955 "el nombre ya esta en uso")
--   3. Verificar con las consultas finales
--   4. Aplicar ANTES de publicar el API
-- =============================================================================


-- -----------------------------------------------------------------------------
-- PASO 1 - Columnas nuevas en SHM_PRODUCCION
-- -----------------------------------------------------------------------------

ALTER TABLE SHM_PRODUCCION ADD (
  PAGO_FLG_ESTADO       NUMBER(3),
  PAGO_MONTO_DESCUENTO  NUMBER(15,2),
  PAGO_NUMERO_RETENCION VARCHAR2(50),
  PAGO_MONTO_RETENCION  NUMBER(15,2)
)
/

COMMENT ON COLUMN SHM_PRODUCCION.PAGO_FLG_ESTADO IS 'Estado del pago informado por HHMM (6 = pagado). Solo lo llena el API de pagos'
/
COMMENT ON COLUMN SHM_PRODUCCION.PAGO_MONTO_DESCUENTO IS 'Total de descuentos informado por HHMM (incluye la detraccion)'
/
COMMENT ON COLUMN SHM_PRODUCCION.PAGO_NUMERO_RETENCION IS 'Numero del comprobante de retencion informado por HHMM'
/
COMMENT ON COLUMN SHM_PRODUCCION.PAGO_MONTO_RETENCION IS 'Monto de retencion informado por HHMM'
/

-- -----------------------------------------------------------------------------
-- PASO 2 - Detalle de descuentos
-- -----------------------------------------------------------------------------

CREATE TABLE SHM_PRODUCCION_PAGO_DESCUENTO (
  ID_PRODUCCION_PAGO_DESCUENTO  NUMBER    NOT NULL,
  ID_PRODUCCION                 NUMBER    NOT NULL,
  ORDEN                         NUMBER(5) NOT NULL,
  TIPO_DESCUENTO                VARCHAR2(20 CHAR),
  DESCRIPCION_DESCUENTO         VARCHAR2(300 CHAR),
  MTO_ITEM                      NUMBER(15,2),
  NUMERO_DOCUMENTO              VARCHAR2(50 CHAR),
  GUID_REGISTRO                 VARCHAR2(100),
  ACTIVO                        NUMBER(1) DEFAULT 1 NOT NULL,
  ID_CREADOR                    NUMBER,
  FECHA_CREACION                DATE,
  ID_MODIFICADOR                NUMBER,
  FECHA_MODIFICACION            DATE,
  CONSTRAINT PK_SHM_PROD_PAGO_DSCTO PRIMARY KEY (ID_PRODUCCION_PAGO_DESCUENTO),
  CONSTRAINT FK_SHM_PROD_PAGO_DSCTO_01 FOREIGN KEY (ID_PRODUCCION) REFERENCES SHM_PRODUCCION (ID_PRODUCCION)
)
/

COMMENT ON TABLE SHM_PRODUCCION_PAGO_DESCUENTO IS 'Detalle de descuentos del pago de una factura, informado por HHMM'
/

CREATE SEQUENCE SHM_PRODUCCION_PAGO_DSCTO_SEQ START WITH 1 INCREMENT BY 1 NOCACHE NOCYCLE
/

CREATE INDEX IX_SHM_PROD_PAGO_DSCTO ON SHM_PRODUCCION_PAGO_DESCUENTO (ID_PRODUCCION)
/

-- -----------------------------------------------------------------------------
-- Verificacion
-- -----------------------------------------------------------------------------

-- Debe devolver 4 filas
SELECT COLUMN_NAME FROM USER_TAB_COLUMNS
 WHERE TABLE_NAME = 'SHM_PRODUCCION'
   AND COLUMN_NAME IN ('PAGO_FLG_ESTADO', 'PAGO_MONTO_DESCUENTO', 'PAGO_NUMERO_RETENCION',
                       'PAGO_MONTO_RETENCION')
/

-- Debe devolver 13 filas
SELECT COLUMN_NAME FROM USER_TAB_COLUMNS WHERE TABLE_NAME = 'SHM_PRODUCCION_PAGO_DESCUENTO' ORDER BY COLUMN_ID
/

-- Debe devolver 1 fila
SELECT SEQUENCE_NAME FROM USER_SEQUENCES WHERE SEQUENCE_NAME = 'SHM_PRODUCCION_PAGO_DSCTO_SEQ'
/

-- -----------------------------------------------------------------------------
-- Reversa (solo si es necesario; borra los datos de pago informados por HHMM)
-- -----------------------------------------------------------------------------
-- DROP TABLE SHM_PRODUCCION_PAGO_DESCUENTO;
-- DROP SEQUENCE SHM_PRODUCCION_PAGO_DSCTO_SEQ;
-- ALTER TABLE SHM_PRODUCCION DROP (PAGO_FLG_ESTADO, PAGO_MONTO_DESCUENTO, PAGO_NUMERO_RETENCION,
--                                  PAGO_MONTO_RETENCION);

-- -----------------------------------------------------------------------------
-- Solo en un ambiente donde se aplico la version anterior de este parche (con 6 columnas):
-- eliminar las 2 que ya no se usan, DESPUES de publicar la version nueva de las aplicaciones.
-- -----------------------------------------------------------------------------
-- ALTER TABLE SHM_PRODUCCION DROP (PAGO_BANCO_DEPOSITO, PAGO_NUMERO_DEPOSITO);
