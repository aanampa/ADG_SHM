-- =============================================================================
-- PARCHE: Envio de accesos a las companias cargadas masivamente
-- =============================================================================
-- Descripcion : Agrega a SHM_SEG_USUARIO las fechas de envio del correo de bienvenida y de
--               activacion del acceso (cuando la compania crea su contrasena), y dos parametros
--               del envio masivo de accesos.
-- Autor       : ADG Antonio
-- Fecha       : 2026-11-22
-- Ambiente    : Todos
-- Base        : XEPDB1 / usuario shm_dev
-- =============================================================================
-- INSTRUCCIONES DE APLICACION
--   1. Conectar como shm_dev al ambiente correspondiente
--   2. Ejecutar el script completo (se puede ejecutar mas de una vez; ignorar ORA-01430
--      "la columna ya existe" en los ALTER TABLE)
--   3. Verificar con los SELECT finales: 2 columnas y 2 parametros
--   4. Aplicar ANTES de publicar la pantalla "Enviar accesos"
-- =============================================================================

ALTER TABLE SHM_SEG_USUARIO ADD (FECHA_ENVIO_BIENVENIDA DATE)
/
ALTER TABLE SHM_SEG_USUARIO ADD (FECHA_ACTIVACION DATE)
/

COMMENT ON COLUMN SHM_SEG_USUARIO.FECHA_ENVIO_BIENVENIDA IS 'Fecha en que se envio el correo de bienvenida con el enlace para crear la contrasena (carga masiva)'
/
COMMENT ON COLUMN SHM_SEG_USUARIO.FECHA_ACTIVACION IS 'Fecha en que el usuario creo su contrasena desde el enlace de bienvenida'
/

-- -----------------------------------------------------------------------------
-- Parametros (solo si no existen)
-- -----------------------------------------------------------------------------

INSERT INTO SHM_PARAMETRO (ID_PARAMETRO, CODIGO, DESCRIPCION, VALOR, GUID_REGISTRO, ACTIVO, ID_CREADOR, FECHA_CREACION, TIPO_PARAMETRO)
SELECT SHM_PARAMETRO_SEQ.NEXTVAL, 'CARGA_MASIVA_ENLACE_DIAS',
       'Dias de vigencia del enlace para crear la contrasena que se envia a las companias cargadas masivamente', '7', SYS_GUID(), 1, 1, SYSDATE, 'NUMERICO'
  FROM DUAL WHERE NOT EXISTS (SELECT 1 FROM SHM_PARAMETRO WHERE CODIGO = 'CARGA_MASIVA_ENLACE_DIAS')
/

INSERT INTO SHM_PARAMETRO (ID_PARAMETRO, CODIGO, DESCRIPCION, VALOR, GUID_REGISTRO, ACTIVO, ID_CREADOR, FECHA_CREACION, TIPO_PARAMETRO)
SELECT SHM_PARAMETRO_SEQ.NEXTVAL, 'CARGA_MASIVA_PAUSA_MS',
       'Milisegundos de pausa entre cada correo en el envio masivo de accesos', '1500', SYS_GUID(), 1, 1, SYSDATE, 'NUMERICO'
  FROM DUAL WHERE NOT EXISTS (SELECT 1 FROM SHM_PARAMETRO WHERE CODIGO = 'CARGA_MASIVA_PAUSA_MS')
/

COMMIT
/

-- -----------------------------------------------------------------------------
-- Verificacion
-- -----------------------------------------------------------------------------

-- Debe devolver 2 filas
SELECT COLUMN_NAME FROM USER_TAB_COLUMNS
 WHERE TABLE_NAME = 'SHM_SEG_USUARIO' AND COLUMN_NAME IN ('FECHA_ENVIO_BIENVENIDA', 'FECHA_ACTIVACION')
/

-- Debe devolver 2 filas
SELECT CODIGO, VALOR FROM SHM_PARAMETRO
 WHERE CODIGO IN ('CARGA_MASIVA_ENLACE_DIAS', 'CARGA_MASIVA_PAUSA_MS')
/
