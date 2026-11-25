-- =====================================================================
-- Limpiar los 3 proveedores ficticios de la prueba de carga masiva (SOLO PRUEBAS)
-- Archivo de prueba: docs/requerimientos/05_carga_masiva_companias/prueba_3_proveedores.csv
--
-- Borra FISICAMENTE (solo estos datos de prueba): bitacora, usuarios y companias de los RUC
-- 20999000011, 20999000022 y 20999000033. No usa soft delete porque son datos de prueba y asi el
-- RUC y el codigo quedan libres para repetir la prueba.
--
-- Uso: PASO 1 (revisar), PASO 2 (borrar), revisar las filas, COMMIT (o ROLLBACK), PASO 3 (verificar).
-- Si el PASO 1 muestra producciones u otras referencias, NO ejecutar el PASO 2.
-- =====================================================================

-- PASO 1: lo que existe de la prueba --------------------------------------
SELECT em.ID_ENTIDAD_MEDICA, em.CODIGO_ENTIDAD, em.RUC, em.RAZON_SOCIAL, em.ACTIVO,
       (SELECT COUNT(*) FROM SHM_SEG_USUARIO u WHERE u.ID_ENTIDAD_MEDICA = em.ID_ENTIDAD_MEDICA) AS USUARIOS,
       (SELECT COUNT(*) FROM SHM_PRODUCCION p WHERE p.ID_ENTIDAD_MEDICA = em.ID_ENTIDAD_MEDICA)  AS PRODUCCIONES,
       (SELECT COUNT(*) FROM SHM_ENTIDAD_CUENTA_BANCO c WHERE c.ID_ENTIDAD_MEDICA = em.ID_ENTIDAD_MEDICA) AS CUENTAS
  FROM SHM_ENTIDAD_MEDICA em
 WHERE em.RUC IN ('20999000011', '20999000022', '20999000033');
-- Esperado: 3 filas, USUARIOS = 1, PRODUCCIONES = 0, CUENTAS = 0.

-- PASO 2: borrar ------------------------------------------------------------
-- 2.1 Bitacora de las companias (CARGA_MASIVA) y de sus usuarios
DELETE FROM SHM_BITACORA
 WHERE (ENTIDAD = 'SHM_ENTIDAD_MEDICA'
        AND ID_ENTIDAD IN (SELECT ID_ENTIDAD_MEDICA FROM SHM_ENTIDAD_MEDICA
                            WHERE RUC IN ('20999000011', '20999000022', '20999000033')))
    OR (ENTIDAD = 'SHM_SEG_USUARIO'
        AND ID_ENTIDAD IN (SELECT ID_USUARIO FROM SHM_SEG_USUARIO
                            WHERE LOGIN IN ('20999000011', '20999000022', '20999000033')));

-- 2.2 Usuarios (login = RUC)
DELETE FROM SHM_SEG_USUARIO
 WHERE LOGIN IN ('20999000011', '20999000022', '20999000033');

-- 2.3 Companias
DELETE FROM SHM_ENTIDAD_MEDICA
 WHERE RUC IN ('20999000011', '20999000022', '20999000033');

-- Revisar las "filas eliminadas" (esperado: usuarios 3, companias 3) y luego:  COMMIT;  (o ROLLBACK;)

-- PASO 3: verificar -----------------------------------------------------------
SELECT COUNT(*) AS COMPANIAS_RESTANTES FROM SHM_ENTIDAD_MEDICA WHERE RUC IN ('20999000011', '20999000022', '20999000033');
SELECT COUNT(*) AS USUARIOS_RESTANTES  FROM SHM_SEG_USUARIO     WHERE LOGIN IN ('20999000011', '20999000022', '20999000033');
-- Esperado: 0 y 0.
