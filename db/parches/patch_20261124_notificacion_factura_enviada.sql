-- =============================================================================
-- PARCHE: Parametro de la notificacion "Factura recibida" para Honorarios Medicos
-- =============================================================================
-- Descripcion : Agrega el parametro NOTIFICACION_FACTURA_ENVIADA_EMAILS con la lista de correos
--               de Honorarios Medicos a los que se avisa cuando una compania medica envia una
--               factura o recibo. Si el valor queda vacio, no se envia ningun aviso.
-- Autor       : ADG Antonio
-- Fecha       : 2026-11-24
-- Ambiente    : Todos
-- Base        : XEPDB1 / usuario shm_dev
-- Impacto     : Solo inserta un parametro. No modifica tablas.
-- =============================================================================
-- INSTRUCCIONES DE APLICACION
--   1. Conectar como shm_dev al ambiente correspondiente
--   2. Ejecutar el script completo (se puede ejecutar mas de una vez)
--   3. Cambiar el valor del parametro por los correos reales (separados por ; )
--      Ejemplo: UPDATE SHM_PARAMETRO SET VALOR = 'honorarios1@sanpablo.com.pe;honorarios2@sanpablo.com.pe'
--                WHERE CODIGO = 'NOTIFICACION_FACTURA_ENVIADA_EMAILS'; COMMIT;
--   4. Verificar con el SELECT final: debe devolver 1 fila
-- =============================================================================

INSERT INTO SHM_PARAMETRO (ID_PARAMETRO, CODIGO, DESCRIPCION, VALOR, GUID_REGISTRO, ACTIVO, ID_CREADOR, FECHA_CREACION, TIPO_PARAMETRO)
SELECT SHM_PARAMETRO_SEQ.NEXTVAL, 'NOTIFICACION_FACTURA_ENVIADA_EMAILS',
       'Correos de Honorarios Medicos a los que se avisa cuando una compania medica envia una factura o recibo (separados por ;). Vacio = no se avisa',
       ' ', SYS_GUID(), 1, 1, SYSDATE, 'TEXTO'
  FROM DUAL WHERE NOT EXISTS (SELECT 1 FROM SHM_PARAMETRO WHERE CODIGO = 'NOTIFICACION_FACTURA_ENVIADA_EMAILS')
/

COMMIT
/

-- Verificacion (debe devolver 1 fila)
SELECT CODIGO, VALOR, ACTIVO FROM SHM_PARAMETRO WHERE CODIGO = 'NOTIFICACION_FACTURA_ENVIADA_EMAILS'
/
