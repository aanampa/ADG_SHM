# Req 05 - Sincronizar cuentas bancarias con SAP (propuesta final)

> **Documento de detalle.** La propuesta final de todo el requerimiento está en [propuesta_final.md](propuesta_final.md). Si algo difiere, vale esa.

**Fecha:** 22/11/2026 · **Estado:** aprobada en lo funcional, pendiente de implementar

## 1. Qué se resuelve

El CSV de la carga masiva no trae datos bancarios. Hoy las cuentas llegan desde SAP, una compañía a la vez, con el botón **Sincronizar cuentas** de cada compañía. Con unas 300 compañías por sede no es práctico.

Para crear una cuenta, el banco debe existir en el catálogo `SHM_BANCO`. Hoy ese catálogo solo se llena con el endpoint del API `sincronizar-bancos` (desde Swagger) o a mano, sin ninguna pantalla que lo haga desde SAP.

**Esta propuesta tiene dos partes que se complementan:**
1. **Sincronizar bancos** con SAP desde la pantalla **Mantenimiento → Bancos** (botón nuevo).
2. **Sincronizar cuentas** con SAP desde una pantalla nueva, que usa ese catálogo.

## 2. Decisiones tomadas

| Tema | Decisión |
|------|----------|
| Quién entra a la lista de cuentas | Compañías activas, con código de acreedor y **sin ninguna cuenta bancaria activa** |
| Banco que no está en el catálogo | **La cuenta no se crea.** Se informa el motivo para cargar el banco y reintentar |
| Banco excluido | Se omite, igual que hoy (parámetro `SHM_EXCLUYE_BANCO`, hoy `BA020`) |
| Cuenta que ya existe | Se omite, no se duplica |
| Reintento | Seguro: solo se toman las compañías que siguen sin cuenta |
| Catálogo de bancos | Se carga desde SAP con un botón en la pantalla de Bancos. El endpoint del API sigue funcionando |
| Catálogo vacío | La pantalla de cuentas muestra un aviso y **bloquea** la sincronización |

## 3. Sincronizar bancos (pantalla Bancos)

**Cambio en Mantenimiento → Bancos:** un botón **Sincronizar con SAP**.

1. Pide a SAP la lista de bancos (`COD_BANCOSet`).
2. Compara con `SHM_BANCO` por el código del banco (por ejemplo `BA010`).
3. **Crea los que faltan. No modifica ni elimina** los existentes.
4. Muestra el resumen: creados, ya existentes y errores (por ejemplo, bancos que SAP envía sin código).

Se usa la misma lógica del endpoint actual, que pasa a un servicio común para que el botón y el API hagan exactamente lo mismo. Queda registrado en la bitácora.

## 4. Sincronizar cuentas (pantalla nueva)

### 4.1 Cómo lo usa TI o el administrador

1. Entra a **Mantenimiento → Sincronizar cuentas**.
2. Lee el **aviso del catálogo de bancos** de la parte superior (ver 4.2).
3. Ve la lista de compañías sin cuenta, con filtro por sede y búsqueda.
4. Marca a quiénes sincronizar (o todas) y presiona **Sincronizar seleccionadas**.
5. La pantalla consulta a SAP por tandas y muestra el avance.
6. Al final ve una fila por compañía con el resultado y el motivo. Puede **reintentar solo las que fallaron**.

### 4.2 Aviso del catálogo de bancos

| Situación | Aviso en la pantalla | Efecto |
|-----------|----------------------|--------|
| Catálogo con bancos | Aviso informativo: "N bancos cargados. Si SAP devuelve una cuenta de un banco que no está en el catálogo, esa cuenta no se crea" | La sincronización funciona |
| Catálogo vacío | Aviso amarillo: "El catálogo de bancos está vacío. Sin bancos, ninguna cuenta se puede crear" | El botón **Sincronizar** queda **bloqueado** |

Ambos avisos traen el enlace **¿Cómo cargar los bancos?**, que explica: usar **Sincronizar con SAP** en Mantenimiento → Bancos, o **Bancos → Nuevo** para un banco puntual, y luego presionar **Actualizar** en esta pantalla. También recuerda que los bancos del parámetro `SHM_EXCLUYE_BANCO` se omiten a propósito.

### 4.3 Resultado por compañía

| Resultado | Qué significa | Qué hacer |
|-----------|---------------|-----------|
| **Cuentas creadas** | Se registraron N cuentas | Nada |
| **SAP sin cuentas** | SAP no devolvió cuentas para ese acreedor | Revisar el código de acreedor o que SAP la tenga registrada |
| **Banco no está en el catálogo** | La cuenta no se creó porque su banco no existe en `SHM_BANCO` | Sincronizar bancos (o agregarlo a mano) y reintentar |
| **Banco excluido** | Todas las cuentas son de bancos excluidos | Nada, es lo esperado |
| **Varias cuentas activas** | Se crearon las cuentas, pero la compañía quedó con más de una activa | Dejar una sola activa (ver 5) |
| **Error de conexión** | SAP no respondió | Reintentar |

## 5. Una regla del sistema que hay que tener presente

Para **solicitar una factura**, la compañía debe tener **una sola cuenta bancaria activa**. Si tiene dos o más, la solicitud queda bloqueada con el mensaje "Debe dejar solo una activa". Por eso la pantalla marca las compañías que quedan con más de una cuenta, para que Honorarios las revise antes de solicitar facturas.

## 6. Ritmo y carga sobre SAP

- Una consulta por compañía, una por una, con pausa de 200 ms entre consultas (parámetro, igual que el servicio de pagos).
- Tandas de 10 compañías por petición.
- Si SAP falla 5 veces seguidas por una falla real, se detiene y se informa. Una respuesta "sin cuentas" no cuenta como falla.
- Se puede cerrar la pantalla: lo ya sincronizado queda registrado y al volver se retoma.

## 7. Qué se construye

| Pieza | Detalle |
|-------|---------|
| Servicio de bancos | `SincronizacionBancosService`: lógica del endpoint actual en un solo lugar. Lo usan el botón de Bancos y el API |
| Botón en Bancos | Acción nueva `SincronizarSap` en `BancoController` y el botón con su resumen en la pantalla actual |
| Servicio de cuentas | `SincronizacionCuentasService`: reúne la lógica que hoy está repetida en `EntidadMedicaController` y en `ProduccionInterfaceService`. Lo usan el botón por compañía, la interfaz de producciones y la pantalla nueva. Incluye la regla de no crear cuentas de bancos no catalogados |
| Datos | Consulta de pendientes con la columna correcta, `SHM_ENTIDAD_CUENTA_BANCO.ID_ENTIDAD_MEDICA`, y conteo de bancos del catálogo |
| Controlador | `SincronizarCuentasController` (Portal Administrativo): lista, estado del catálogo, tanda y reintento |
| Pantalla | **Sincronizar cuentas**, con los dos avisos del catálogo, lista, avance y resultado |
| Parche SQL | Opción de menú **Sincronizar cuentas**, con el rol de administración |
| Guía | Pasos para el operador y verificación previa |

**Cambio de comportamiento a tener en cuenta:** el botón actual de sincronizar cuentas por compañía y la interfaz de producciones también dejan de crear cuentas cuyo banco no esté en el catálogo, porque comparten el mismo servicio. Hoy esas cuentas se crean sin banco.

## 8. Antes de usarla

| # | Tema | Para qué |
|---|------|----------|
| 1 | Ejecutar **Sincronizar con SAP** en Bancos en el ambiente | Sin catálogo, ninguna cuenta se crearía |
| 2 | Revisar el parámetro `SHM_EXCLUYE_BANCO` | Que no se omitan cuentas válidas |
| 3 | Probar con 1 o 2 acreedores reales | Ver qué devuelve SAP en ese ambiente |
| 4 | Confirmar con SAP el volumen | Unas 300 consultas por sede |

## 9. Orden de implementación

1. Servicio de bancos y botón **Sincronizar con SAP** en Bancos.
2. Servicio único de cuentas y regla de banco no catalogado.
3. Pantalla **Sincronizar cuentas** con los avisos del catálogo.
4. Parche SQL y guía.
5. Prueba con 1 o 2 acreedores reales.

## 10. Qué no incluye

- Actualizar cuentas de compañías que ya tienen alguna. Es posible después, con una casilla opcional.
- Desactivar cuentas o bancos que SAP ya no tenga.
- Modificar el nombre de un banco ya cargado.

## 11. Prototipo

[prototipo/sincronizar_cuentas.html](prototipo/sincronizar_cuentas.html): pantalla de cuentas con los dos avisos del catálogo. La barra negra inferior cambia entre catálogo cargado y vacío.
