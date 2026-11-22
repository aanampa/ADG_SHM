# Guía de instalación - Mejoras de noviembre 2026

Instalación de todas las mejoras en un ambiente (pruebas o producción), en el orden correcto.

> **Estado de las mejoras:** la liberación de pagos en SAP y la corrección de facturas pendientes ya se probaron en pruebas. La **carga masiva de compañías**, la **sincronización de pagos con aviso** y el **estado Pagado con su bitácora** están desarrolladas pero **pendientes de probar** en el ambiente de pruebas. Instalarlas primero allí.
>
> **¿Ya se desplegó una versión anterior de esta guía?** Ver la sección 11: indica qué volver a hacer.

---

## 1. Qué se instala

| # | Mejora | Qué hace |
|---|--------|----------|
| 1 | **Campos de liquidación** (Req 01) | Guarda los códigos SAP de la factura y de la detracción que llegan con la liquidación |
| 2 | **Liberación de pagos en SAP** (Req 02) | Al aprobar el último nivel de una orden de pago, libera los comprobantes en SAP. Si un comprobante tiene un dato faltante, se liberan los demás y Tesorería reintenta el resto. La pantalla **Sedes** tiene el campo nuevo **Sociedad SAP** |
| 3 | **Corrección de facturas pendientes** | Una factura anulada y solicitada de nuevo vuelve a aparecer en "Facturas Pendientes" de la compañía médica |
| 4 | **Carga masiva de compañías** (Req 05) | Opción nueva **Mantenimiento → Carga Masiva Companias**: carga por CSV las compañías y sus usuarios |
| 5 | **Sincronización de pagos y aviso** (Req 06 y 07) | Servicio de Windows que cada 30 minutos consulta a SAP el pago de las facturas, avisa por correo a las compañías y, si se enciende, marca cada factura como pagada. **Registrar pago** de Tesorería y el servicio dejan el pago en la bitácora de la factura, y el portal de la compañía muestra etiquetas claras ("Pago informado", "Aviso de pago") |
| 6 | **Estado Pagado y bitácora** (Req 07) | **Registrar pago** de Tesorería y el servicio dejan en la bitácora de la factura cuándo y cómo se pagó (y en la de la orden cuando queda Pagada). El portal de la compañía muestra las etiquetas "Pago informado" y "Aviso de pago", y el nombre "Sistema" cuando lo hace el proceso automático. El marcado automático de facturas pagadas nace **apagado** |
| 7 | **Log de las tramas a SAP** | El log guarda lo que se envía y recibe de SAP al liberar un pago y al consultar el estado de una factura |

---

## 2. Antes de empezar

1. **Respaldo** de las carpetas de las aplicaciones que se van a publicar (sección 5).
2. Tener a mano el usuario `shm_dev` de Oracle del ambiente.
3. **No sobrescribir** el `appsettings.json` de los servidores.

---

## 3. Paso 1 - Ver qué parches ya están aplicados

Ejecutar esta consulta como `shm_dev`. Solo se ejecutan los parches que salgan **PENDIENTE**.

```sql
SELECT 'P1 - Campos de liquidacion (20261105)' AS PARCHE,
       CASE WHEN COUNT(*) = 2 THEN 'APLICADO' ELSE 'PENDIENTE' END AS ESTADO
  FROM USER_TAB_COLUMNS
 WHERE TABLE_NAME = 'SHM_PRODUCCION' AND COLUMN_NAME IN ('CODSAP_CPM', 'CODSAP_DETRAC')
UNION ALL
SELECT 'P2 - Sociedad SAP de las sedes (20261111)',
       CASE WHEN COUNT(*) = 1 THEN 'APLICADO' ELSE 'PENDIENTE' END
  FROM USER_TAB_COLUMNS
 WHERE TABLE_NAME = 'SHM_SEDE' AND COLUMN_NAME = 'CODIGO_SOCIEDAD_SAP'
UNION ALL
SELECT 'P3 - Tabla de liberacion de pagos (20261111)',
       CASE WHEN COUNT(*) = 1 THEN 'APLICADO' ELSE 'PENDIENTE' END
  FROM USER_TABLES
 WHERE TABLE_NAME = 'SHM_ORDEN_PAGO_LIBERACION'
UNION ALL
SELECT 'P4 - Correccion de facturas pendientes (20261116)',
       CASE WHEN COUNT(*) = 0 THEN 'SIN FILAS POR CORREGIR' ELSE 'PENDIENTE (' || COUNT(*) || ' filas)' END
  FROM SHM_PRODUCCION
 WHERE ACTIVO = 1 AND ESTADO IN ('FACTURA_SOLICITADA', 'FACTURA_DEVUELTA') AND ESTADO_COMPROBANTE IS NULL
UNION ALL
SELECT 'P5 - Menu Carga Masiva Companias (20261120)',
       CASE WHEN COUNT(*) >= 1 THEN 'APLICADO' ELSE 'PENDIENTE' END
  FROM SHM_SEG_OPCION
 WHERE URL = 'CargaMasivaCompania/Index'
UNION ALL
SELECT 'P6 - Sincronizacion de pagos (20261120)',
       CASE WHEN (SELECT COUNT(*) FROM USER_TAB_COLUMNS
                   WHERE TABLE_NAME = 'SHM_PRODUCCION' AND COLUMN_NAME = 'PAGO_FECHA_NOTIFICACION') = 1
             AND (SELECT COUNT(*) FROM SHM_PARAMETRO
                   WHERE CODIGO = 'SINCRONIZACION_PAGOS_MARCAR_PAGADA') = 1
            THEN 'APLICADO' ELSE 'PENDIENTE' END
  FROM DUAL;
```

---

## 4. Paso 2 - Ejecutar los parches, en este orden

Todos están en la carpeta `db/parches/`. **Respetar el orden.** La liberación de pagos usa las columnas del P1 y la sociedad del P2, por eso van primero.

| Orden | Archivo | Cuándo se ejecuta | Qué hace | Cómo verificar |
|-------|---------|-------------------|----------|----------------|
| **P1** | `patch_20261105_campos_liquidacion_sap.sql` | Si salió PENDIENTE | Agrega `CODSAP_CPM` y `CODSAP_DETRAC` a `SHM_PRODUCCION` | La consulta del PASO 3 del propio script |
| **P2** | `patch_20261111_sede_codigo_sociedad_sap.sql` | Si salió PENDIENTE | Agrega `CODIGO_SOCIEDAD_SAP` a `SHM_SEDE` y carga la sociedad de las sedes 01, 02, 03, 08, 09, 10, 11, 12, 13, 14, 15, 26 y 30 | El PASO 4 del script lista las sedes |
| **P3** | `patch_20261111_liberacion_pagos_sap.sql` | Si salió PENDIENTE | Crea la tabla `SHM_ORDEN_PAGO_LIBERACION` y su secuencia | El PASO 4 del script |
| **P4** | `patch_20261116_fix_estado_comprobante_pendientes.sql` | Si hay filas por corregir | Corrige las facturas solicitadas que no aparecían en "Facturas Pendientes" | El PASO 3 del script no debe devolver filas |
| **P5** | `patch_20261120_menu_carga_masiva_companias.sql` | Si salió PENDIENTE (se puede repetir) | Crea la opción de menú **Carga Masiva Companias** y la asigna al rol administrador | El SELECT final devuelve 1 fila |
| **P6** | `patch_20261120_sincronizacion_pagos.sql` | Si salió PENDIENTE | Agrega la columna `PAGO_FECHA_NOTIFICACION` y los 10 parámetros `SINCRONIZACION_PAGOS_*` (el aviso a las compañías y el marcado automático de facturas pagadas nacen **apagados**) | Los SELECT finales devuelven 1 y 10 filas |

**Notas**
- **P1, P2 y P3** crean columnas o tablas: **no repetirlos**. Si el primer `ALTER TABLE` falla con `ORA-01430` o `ORA-00955`, el objeto ya existía.
- **P6** puede ejecutarse otra vez: si ya se había aplicado una versión anterior, el `ALTER TABLE` falla con `ORA-01430` (ignorarlo) y el script solo agrega los parámetros que falten. El P6 actual incluye `SINCRONIZACION_PAGOS_MARCAR_PAGADA`, que la versión anterior no tenía.
- **P4** solo corrige datos; se puede volver a ejecutar sin problema.
- **P2** carga las sociedades de las sedes que se indican. Las sedes que no figuren se completan después (sección 7).

Terminados los parches, volver a ejecutar la consulta del Paso 1: no debe quedar ningún **PENDIENTE**.

---

## 5. Paso 3 - Publicar las aplicaciones

Ejecutar **después** de los parches.

| Aplicación | Ruta en el servidor 192.1.0.173 | Application Pool | ¿Publicar? |
|------------|--------------------------------|------------------|------------|
| **Portal Administrativo** | `D:\appweb\shmappwebadmin` | `shm_webadmin_pool` | **Sí, obligatorio** |
| **Portal de Compañías Médicas** | `D:\appweb\shmappwebcompania` | el de ese portal | **Sí, obligatorio** |
| **API REST** | `D:\appweb\shmappapi` | `shm_api_pool` | Recomendado |

- **Portal Administrativo:** lleva la liberación a SAP, la carga masiva, el log, la corrección de facturas y la bitácora de **Registrar pago**.
- **Portal de Compañías:** lleva las etiquetas "Pago informado" y "Aviso de pago", el nombre "Sistema" en la bitácora y la corrección de facturas pendientes.
- **API:** lleva la corrección de facturas pendientes cuando HHMM anula una producción por la interfaz.
- Publicar **sin sobrescribir `appsettings.json`**.
- Reciclar el Application Pool de cada aplicación publicada.

---

## 6. Paso 4 - Instalar el servicio de pagos

Seguir la guía [requerimientos/06_notificacion_pago/guia_instalacion_servicio.md](requerimientos/06_notificacion_pago/guia_instalacion_servicio.md): copiar el servicio a `C:\SHM\ServicioPagos`, completar su `appsettings.json`, probarlo como consola e instalarlo como servicio de Windows.

El servicio **nace con el aviso a las compañías y el marcado automático apagados**: sincroniza con SAP y registra el pago en la bitácora, pero no envía correos ni cambia estados.

Para **actualizar** un servicio ya instalado, ver "Actualizar a una nueva versión" en esa misma guía.

---

## 7. Paso 5 - Datos a completar

1. **Sociedad SAP de cada sede.** Sin ella, las órdenes de esa sede quedan con error al liberarse. Sedes activas que aún no la tienen:

```sql
SELECT ID_SEDE, CODIGO, NOMBRE FROM SHM_SEDE WHERE ACTIVO = 1 AND CODIGO_SOCIEDAD_SAP IS NULL;
```

Se cargan desde **Sedes → Editar → Sociedad SAP**, o con:

```sql
UPDATE SHM_SEDE SET CODIGO_SOCIEDAD_SAP = '<codigo SAP>' WHERE CODIGO = '<codigo sede>';
COMMIT;
```

2. **Comprobantes antiguos sin código SAP.** Las facturas de órdenes aprobadas sin `CODSAP_CPM` no se pueden liberar. Para listarlas use la consulta `docs/requerimientos/02_liberacion_pagos/consulta_comprobantes_sin_codigo_sap.sql`.

3. **Catálogo de bancos** (`SHM_BANCO`) cargado, para que las cuentas bancarias queden con su banco.

4. **Facturas que ya se pagaron antes de instalar.** Si una factura ya figura pagada pero quedó con el estado o la bitácora incompletos, se corrige con el script `scripts/Fix-PagoProduccion.sql` (cambiar el ID de la producción; trae un paso de consulta, la corrección sin `COMMIT` y la verificación). No necesita el P6.

---

## 8. Paso 6 - Verificación final

| Qué | Cómo se ve |
|-----|------------|
| Menú nuevo | Entrar al Portal Administrativo con un usuario administrador: aparece **Mantenimiento → Carga Masiva Companias** (cerrar sesión y volver a entrar si no aparece) |
| Sedes | **Sedes → Editar** muestra el campo **Sociedad SAP** |
| Liberación | En el detalle de una orden aprobada en Tesorería aparece la tarjeta **Liberación SAP** |
| Log de SAP | Al liberar o al pulsar **Sincronizar con SAP**, el log del Portal Administrativo (`Logs\Log_AAAAMMDD.txt`) muestra las líneas `Request de liberacion SAP` o `Consultando datos de factura en SAP ... Url:` |
| Bitácora del pago | Al usar **Registrar pago** en Tesorería, la factura muestra en su bitácora `Factura pagada. Fecha de pago ...`; en el portal de la compañía se ve esa línea con la etiqueta **Pagada** |
| Etiquetas del portal de compañías | Los registros `ACTUALIZAR_ESTADO_PAGO` se ven como **Pago informado**, los `AVISO_PAGO` como **Aviso de pago**, y los que hace el proceso automático dicen **Sistema** |
| Servicio de pagos | `services.msc` muestra **SHM - Sincronizacion de pagos** en ejecución; su log (`C:\SHM\ServicioPagos\Logs\`) muestra `Sincronizacion de pagos: pendientes ...` cada 30 minutos entre las 7:00 y las 20:00 |

---

## 9. Encender el aviso de pago a las compañías

Se hace **cuando se indique**, después de comprobar que la sincronización funciona. En Oracle:

```sql
-- Solo se avisan los pagos desde la fecha de salida (dd/MM/yyyy)
UPDATE SHM_PARAMETRO SET VALOR = '20/11/2026' WHERE CODIGO = 'SINCRONIZACION_PAGOS_AVISO_DESDE';
UPDATE SHM_PARAMETRO SET VALOR = 'S' WHERE CODIGO = 'SINCRONIZACION_PAGOS_AVISO_ACTIVO';
COMMIT;
```

Se toma en la siguiente ejecución, sin reiniciar el servicio. Para apagarlo, poner `'N'`.

**Marcado automático de facturas pagadas** (también nace apagado). Cuando se indique:

```sql
UPDATE SHM_PARAMETRO SET VALOR = 'S' WHERE CODIGO = 'SINCRONIZACION_PAGOS_MARCAR_PAGADA';
COMMIT;
```

Cada factura que SAP informa `PAGADA` pasa a **Factura Pagada**, y la orden a **Pagado** cuando todas sus facturas lo están. Queda en la bitácora con el usuario "Sistema".

---

## 10. Retroceso

- **Aplicaciones:** restaurar las carpetas respaldadas y reciclar los Application Pools. El código anterior funciona con los objetos nuevos de la base de datos, por lo que **no es necesario** revertir los parches.
- **Servicio de pagos:** `sc.exe stop SHM.ServicioPagos` y `sc.exe delete SHM.ServicioPagos`.
- **Lo ya liberado en SAP** y **los correos ya enviados** no se revierten.
- Solo si se requiere revertir la base de datos, después de revertir el código:

```sql
-- P6
ALTER TABLE SHM_PRODUCCION DROP COLUMN PAGO_FECHA_NOTIFICACION;
DELETE FROM SHM_PARAMETRO WHERE CODIGO LIKE 'SINCRONIZACION_PAGOS_%';
-- P5
DELETE FROM SHM_SEG_ROL_OPCION WHERE ID_OPCION IN (SELECT ID_OPCION FROM SHM_SEG_OPCION WHERE URL = 'CargaMasivaCompania/Index');
DELETE FROM SHM_SEG_OPCION WHERE URL = 'CargaMasivaCompania/Index';
-- P3
DROP TABLE SHM_ORDEN_PAGO_LIBERACION;
DROP SEQUENCE SHM_ORDEN_PAGO_LIBERACION_SEQ;
-- P2
ALTER TABLE SHM_SEDE DROP COLUMN CODIGO_SOCIEDAD_SAP;
COMMIT;
```

El P1 y el P4 no se revierten (son columnas y datos que el sistema ya usa).

---

## 11. Si ya se desplegó una versión anterior

Para volver a desplegar con los últimos cambios (marcado de facturas pagadas, bitácora del pago, etiquetas y nombre "Sistema"):

| # | Qué hacer | Detalle |
|---|-----------|---------|
| 1 | **Ejecutar de nuevo el P6** | `patch_20261120_sincronizacion_pagos.sql`. El `ALTER TABLE` falla con `ORA-01430` (ignorar) y se agrega el parámetro `SINCRONIZACION_PAGOS_MARCAR_PAGADA`. Verificar que la consulta del Paso 1 diga **APLICADO** |
| 2 | **Publicar de nuevo el Portal Administrativo** | Sin sobrescribir `appsettings.json`; reciclar el Application Pool |
| 3 | **Publicar de nuevo el Portal de Compañías** | Sin sobrescribir `appsettings.json`; reciclar el Application Pool. Ahora es **obligatorio** |
| 4 | **Actualizar el servicio de pagos** | `sc.exe stop SHM.ServicioPagos`, copiar los archivos nuevos **sin reemplazar `appsettings.json`** y `sc.exe start SHM.ServicioPagos` |

Los parámetros que ya se hayan cambiado (por ejemplo, el aviso encendido) **se conservan**: el P6 no los modifica.
