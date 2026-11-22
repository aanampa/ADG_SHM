-- =============================================================================
-- PARCHE: Sincronizacion de pagos con SAP y aviso de pago a la compania medica
-- =============================================================================
-- Descripcion : Agrega la columna que registra cuando se aviso el pago de una factura
--               a la compania medica (para no avisar dos veces) y los parametros del
--               proceso periodico (Windows Service SHM.ServicioPagos).
--               El aviso a las companias (SINCRONIZACION_PAGOS_AVISO_ACTIVO) y el marcado
--               automatico de facturas pagadas (SINCRONIZACION_PAGOS_MARCAR_PAGADA) nacen APAGADOS.
--               Si el parche ya se ejecuto antes, se puede volver a ejecutar completo: el ALTER
--               fallara con ORA-01430 (ignorar) y solo se agregan los parametros que falten.
-- Autor       : ADG Antonio
-- Fecha       : 2026-11-20
-- Ambiente    : Todos
-- Base        : XEPDB1 / usuario shm_dev
-- Impacto     : Una columna nueva (nullable) en SHM_PRODUCCION y 10 parametros nuevos.
--               No modifica datos existentes.
-- =============================================================================
-- INSTRUCCIONES DE APLICACION
--   1. Conectar como shm_dev al ambiente correspondiente
--   2. Ejecutar el script completo (los parametros se insertan solo si no existen;
--      si la columna ya existe, el ALTER fallara con ORA-01430: ignorar ese error)
--   3. Verificar con los SELECT finales
-- =============================================================================

-- -----------------------------------------------------------------------------
-- Columna: fecha en que se aviso el pago a la compania medica
-- -----------------------------------------------------------------------------

ALTER TABLE SHM_PRODUCCION ADD PAGO_FECHA_NOTIFICACION DATE
/

COMMENT ON COLUMN SHM_PRODUCCION.PAGO_FECHA_NOTIFICACION IS 'Fecha en que se aviso por correo a la compania medica que la factura fue pagada. NULL = no avisada'
/

-- -----------------------------------------------------------------------------
-- Parametros del proceso (solo si no existen)
-- -----------------------------------------------------------------------------

INSERT INTO SHM_PARAMETRO (ID_PARAMETRO, CODIGO, DESCRIPCION, VALOR, GUID_REGISTRO, ACTIVO, ID_CREADOR, FECHA_CREACION, TIPO_PARAMETRO)
SELECT SHM_PARAMETRO_SEQ.NEXTVAL, 'SINCRONIZACION_PAGOS_ACTIVO',
       'Proceso periodico de sincronizacion de pagos con SAP encendido (S/N)', 'S', SYS_GUID(), 1, 1, SYSDATE, 'LOGICO'
  FROM DUAL WHERE NOT EXISTS (SELECT 1 FROM SHM_PARAMETRO WHERE CODIGO = 'SINCRONIZACION_PAGOS_ACTIVO')
/

INSERT INTO SHM_PARAMETRO (ID_PARAMETRO, CODIGO, DESCRIPCION, VALOR, GUID_REGISTRO, ACTIVO, ID_CREADOR, FECHA_CREACION, TIPO_PARAMETRO)
SELECT SHM_PARAMETRO_SEQ.NEXTVAL, 'SINCRONIZACION_PAGOS_INTERVALO_MIN',
       'Minutos entre cada ejecucion del proceso de sincronizacion de pagos', '30', SYS_GUID(), 1, 1, SYSDATE, 'NUMERICO'
  FROM DUAL WHERE NOT EXISTS (SELECT 1 FROM SHM_PARAMETRO WHERE CODIGO = 'SINCRONIZACION_PAGOS_INTERVALO_MIN')
/

INSERT INTO SHM_PARAMETRO (ID_PARAMETRO, CODIGO, DESCRIPCION, VALOR, GUID_REGISTRO, ACTIVO, ID_CREADOR, FECHA_CREACION, TIPO_PARAMETRO)
SELECT SHM_PARAMETRO_SEQ.NEXTVAL, 'SINCRONIZACION_PAGOS_HORA_INICIO',
       'Hora (0-23) desde la que se ejecuta el proceso de sincronizacion de pagos', '7', SYS_GUID(), 1, 1, SYSDATE, 'NUMERICO'
  FROM DUAL WHERE NOT EXISTS (SELECT 1 FROM SHM_PARAMETRO WHERE CODIGO = 'SINCRONIZACION_PAGOS_HORA_INICIO')
/

INSERT INTO SHM_PARAMETRO (ID_PARAMETRO, CODIGO, DESCRIPCION, VALOR, GUID_REGISTRO, ACTIVO, ID_CREADOR, FECHA_CREACION, TIPO_PARAMETRO)
SELECT SHM_PARAMETRO_SEQ.NEXTVAL, 'SINCRONIZACION_PAGOS_HORA_FIN',
       'Hora (0-23) hasta la que se ejecuta el proceso de sincronizacion de pagos (no incluida)', '20', SYS_GUID(), 1, 1, SYSDATE, 'NUMERICO'
  FROM DUAL WHERE NOT EXISTS (SELECT 1 FROM SHM_PARAMETRO WHERE CODIGO = 'SINCRONIZACION_PAGOS_HORA_FIN')
/

INSERT INTO SHM_PARAMETRO (ID_PARAMETRO, CODIGO, DESCRIPCION, VALOR, GUID_REGISTRO, ACTIVO, ID_CREADOR, FECHA_CREACION, TIPO_PARAMETRO)
SELECT SHM_PARAMETRO_SEQ.NEXTVAL, 'SINCRONIZACION_PAGOS_PAUSA_MS',
       'Milisegundos de pausa entre cada consulta a SAP', '200', SYS_GUID(), 1, 1, SYSDATE, 'NUMERICO'
  FROM DUAL WHERE NOT EXISTS (SELECT 1 FROM SHM_PARAMETRO WHERE CODIGO = 'SINCRONIZACION_PAGOS_PAUSA_MS')
/

INSERT INTO SHM_PARAMETRO (ID_PARAMETRO, CODIGO, DESCRIPCION, VALOR, GUID_REGISTRO, ACTIVO, ID_CREADOR, FECHA_CREACION, TIPO_PARAMETRO)
SELECT SHM_PARAMETRO_SEQ.NEXTVAL, 'SINCRONIZACION_PAGOS_AVISO_ACTIVO',
       'Enviar aviso de pago por correo a las companias medicas (S/N). Nace apagado', 'N', SYS_GUID(), 1, 1, SYSDATE, 'LOGICO'
  FROM DUAL WHERE NOT EXISTS (SELECT 1 FROM SHM_PARAMETRO WHERE CODIGO = 'SINCRONIZACION_PAGOS_AVISO_ACTIVO')
/

INSERT INTO SHM_PARAMETRO (ID_PARAMETRO, CODIGO, DESCRIPCION, VALOR, GUID_REGISTRO, ACTIVO, ID_CREADOR, FECHA_CREACION, TIPO_PARAMETRO)
SELECT SHM_PARAMETRO_SEQ.NEXTVAL, 'SINCRONIZACION_PAGOS_AVISO_DESDE',
       'Solo se avisan los pagos con fecha de pago desde esta fecha (dd/MM/yyyy). Vacio = sin limite. Poner la fecha de salida antes de encender el aviso', '', SYS_GUID(), 1, 1, SYSDATE, 'TEXTO'
  FROM DUAL WHERE NOT EXISTS (SELECT 1 FROM SHM_PARAMETRO WHERE CODIGO = 'SINCRONIZACION_PAGOS_AVISO_DESDE')
/

INSERT INTO SHM_PARAMETRO (ID_PARAMETRO, CODIGO, DESCRIPCION, VALOR, GUID_REGISTRO, ACTIVO, ID_CREADOR, FECHA_CREACION, TIPO_PARAMETRO)
SELECT SHM_PARAMETRO_SEQ.NEXTVAL, 'SINCRONIZACION_PAGOS_EMAILS',
       'Correos a los que se avisa cuando el proceso de sincronizacion de pagos falla (separados por ;)', 'tesoreria@sanpablo.com.pe', SYS_GUID(), 1, 1, SYSDATE, 'TEXTO'
  FROM DUAL WHERE NOT EXISTS (SELECT 1 FROM SHM_PARAMETRO WHERE CODIGO = 'SINCRONIZACION_PAGOS_EMAILS')
/

INSERT INTO SHM_PARAMETRO (ID_PARAMETRO, CODIGO, DESCRIPCION, VALOR, GUID_REGISTRO, ACTIVO, ID_CREADOR, FECHA_CREACION, TIPO_PARAMETRO)
SELECT SHM_PARAMETRO_SEQ.NEXTVAL, 'SINCRONIZACION_PAGOS_FALLAS_ALERTA',
       'Ejecuciones seguidas con falla antes de enviar el aviso de falla', '3', SYS_GUID(), 1, 1, SYSDATE, 'NUMERICO'
  FROM DUAL WHERE NOT EXISTS (SELECT 1 FROM SHM_PARAMETRO WHERE CODIGO = 'SINCRONIZACION_PAGOS_FALLAS_ALERTA')
/

INSERT INTO SHM_PARAMETRO (ID_PARAMETRO, CODIGO, DESCRIPCION, VALOR, GUID_REGISTRO, ACTIVO, ID_CREADOR, FECHA_CREACION, TIPO_PARAMETRO)
SELECT SHM_PARAMETRO_SEQ.NEXTVAL, 'SINCRONIZACION_PAGOS_MARCAR_PAGADA',
       'Marcar automaticamente como pagada cada factura que SAP informa PAGADA, y la orden como PAGADO cuando todas sus facturas lo estan (S/N). Nace apagado', 'N', SYS_GUID(), 1, 1, SYSDATE, 'LOGICO'
  FROM DUAL WHERE NOT EXISTS (SELECT 1 FROM SHM_PARAMETRO WHERE CODIGO = 'SINCRONIZACION_PAGOS_MARCAR_PAGADA')
/

COMMIT
/

-- -----------------------------------------------------------------------------
-- Verificacion
-- -----------------------------------------------------------------------------

-- Debe devolver 1 fila
SELECT COLUMN_NAME, DATA_TYPE FROM USER_TAB_COLUMNS
 WHERE TABLE_NAME = 'SHM_PRODUCCION' AND COLUMN_NAME = 'PAGO_FECHA_NOTIFICACION'
/

-- Debe devolver 10 filas
SELECT CODIGO, VALOR FROM SHM_PARAMETRO WHERE CODIGO LIKE 'SINCRONIZACION_PAGOS_%' ORDER BY CODIGO
/
