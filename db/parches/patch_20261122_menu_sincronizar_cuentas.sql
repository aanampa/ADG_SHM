-- =============================================================================
-- PARCHE: Opcion de menu "Sincronizar Cuentas"
-- =============================================================================
-- Descripcion : Registra la opcion de menu para sincronizar con SAP las cuentas
--               bancarias de las companias medicas (Mantenimiento > Sincronizar Cuentas)
--               y la asigna al rol ADMINISTRADOR_SISTEMA. No modifica tablas.
-- Autor       : ADG Antonio
-- Fecha       : 2026-11-22
-- Ambiente    : Todos
-- Base        : XEPDB1 / usuario shm_dev
-- Requisito   : Debe existir la opcion padre 'MANTENIMIENTO' y el rol
--               'ADMINISTRADOR_SISTEMA' (vienen en los datos iniciales).
-- =============================================================================
-- INSTRUCCIONES DE APLICACION
--   1. Conectar como shm_dev al ambiente correspondiente
--   2. Ejecutar el script completo (se puede ejecutar mas de una vez)
--   3. Verificar con el SELECT final: debe devolver 1 fila
--   4. Cerrar sesion y volver a entrar en el portal para ver la opcion
-- =============================================================================

-- -----------------------------------------------------------------------------
-- Opcion de menu (solo si no existe)
-- -----------------------------------------------------------------------------

INSERT INTO SHM_SEG_OPCION (ID_OPCION, NOMBRE, URL, ICONO, ORDEN, ID_OPCION_PADRE, ACTIVO, GUID_REGISTRO, ID_CREADOR, FECHA_CREACION)
SELECT SHM_SEG_OPCION_SEQ.NEXTVAL,
       'Sincronizar Cuentas',
       'SincronizarCuentas/Index',
       '<i class="far fa-circle nav-icon"></i>',
       17,
       (SELECT MAX(ID_OPCION) FROM SHM_SEG_OPCION WHERE NOMBRE = 'MANTENIMIENTO'),
       1,
       SYS_GUID(),
       1,
       SYSDATE
  FROM DUAL
 WHERE NOT EXISTS (SELECT 1 FROM SHM_SEG_OPCION WHERE URL = 'SincronizarCuentas/Index')
/

-- -----------------------------------------------------------------------------
-- Asignar la opcion al rol administrador (solo si no esta asignada)
-- -----------------------------------------------------------------------------

INSERT INTO SHM_SEG_ROL_OPCION (ID_ROL, ID_OPCION, ACTIVO, GUID_REGISTRO, ID_CREADOR, FECHA_CREACION)
SELECT r.ID_ROL,
       o.ID_OPCION,
       1,
       SYS_GUID(),
       1,
       SYSDATE
  FROM SHM_SEG_ROL r
 CROSS JOIN SHM_SEG_OPCION o
 WHERE r.CODIGO = 'ADMINISTRADOR_SISTEMA'
   AND o.URL = 'SincronizarCuentas/Index'
   AND NOT EXISTS (SELECT 1
                     FROM SHM_SEG_ROL_OPCION ro
                    WHERE ro.ID_ROL = r.ID_ROL
                      AND ro.ID_OPCION = o.ID_OPCION)
/

COMMIT
/

-- -----------------------------------------------------------------------------
-- Verificacion (debe devolver 1 fila: la opcion, su padre y el rol asignado)
-- -----------------------------------------------------------------------------

SELECT o.NOMBRE AS OPCION, p.NOMBRE AS PADRE, o.URL, r.CODIGO AS ROL, ro.ACTIVO
  FROM SHM_SEG_OPCION o
  LEFT JOIN SHM_SEG_OPCION p ON p.ID_OPCION = o.ID_OPCION_PADRE
  JOIN SHM_SEG_ROL_OPCION ro ON ro.ID_OPCION = o.ID_OPCION
  JOIN SHM_SEG_ROL r ON r.ID_ROL = ro.ID_ROL
 WHERE o.URL = 'SincronizarCuentas/Index'
/
