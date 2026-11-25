# Req 05 - Alta de compañías médicas nuevas: diseño final

**Fecha:** 22/11/2026 · **Estado:** los cinco pasos están implementados y compilan; falta probarlos contra Oracle y SAP

Este es el documento de referencia del requerimiento. Reúne, de punta a punta, todo lo que se hace para que una compañía médica nueva quede lista para trabajar en el portal. Los documentos de detalle de cada parte están en la sección 12.

---

## 1. Qué se resuelve

Para la salida a producción hay que registrar unas 300 compañías por sede (13 sedes), cada una con su usuario, su cuenta bancaria y su acceso al Portal de Compañías. Hacerlo uno por uno, en pantallas separadas, no es práctico.

**Diseño:** cuatro pantallas en el Portal Administrativo, que se usan en este orden y que ejecuta TI o el administrador.

## 2. Vista general

### 2.1 El recorrido de una compañía nueva

| Paso | Qué ocurre | Pantalla (menú) | Quién | Cuándo |
|------|------------|----------------|-------|--------|
| 1 | Se carga el catálogo de bancos desde SAP | **Mantenimiento → Bancos → Sincronizar con SAP** | TI / administrador | Una vez por ambiente, antes del paso 3 |
| 2 | Se crean las compañías y su usuario desde un CSV | **Mantenimiento → Carga masiva compañías** | TI / administrador | Una vez por sede |
| 3 | Se traen las cuentas bancarias desde SAP | **Mantenimiento → Sincronizar cuentas** | TI / administrador | Después de cada carga |
| 4 | Se envía a cada compañía un correo con un enlace para crear su contraseña | **Mantenimiento → Enviar accesos** | TI / administrador | El día de la salida de cada sede |
| 5 | La compañía crea su contraseña, ingresa y puede trabajar | Portal de Compañías | La compañía | Después de recibir el correo |

Los pasos 3 y 4 van en ese orden a propósito: cuando la compañía ingresa, ya debe tener su cuenta bancaria, porque sin ella no se le puede solicitar una factura.

### 2.2 Estado

| Paso | Estado |
|------|--------|
| 1. Sincronizar bancos desde la pantalla | **Implementado** (sin probar) |
| 2. Carga masiva por CSV | **Implementada**, falta probarla contra Oracle |
| 3. Sincronizar cuentas | **Implementado** (sin probar) |
| 4. Enviar accesos | **Implementado** (sin probar) |
| 5. Crear contraseña desde el enlace | **Implementado** (sin probar): se ajustó `UsuarioService` |

---

## 3. Paso 1 - Catálogo de bancos

**Por qué:** para crear una cuenta, su banco debe existir en `SHM_BANCO`. Hoy ese catálogo solo se llena con el endpoint del API `sincronizar-bancos` (desde Swagger) o a mano, sin pantalla.

**Cambio:** botón **Sincronizar con SAP** en la pantalla Bancos.
1. Pide a SAP la lista de bancos (`COD_BANCOSet`).
2. Compara con `SHM_BANCO` por el código del banco (por ejemplo `BA010`).
3. **Crea los que faltan. No modifica ni elimina** los existentes.
4. Muestra el resumen: creados, ya existentes y errores. Queda en la bitácora.

La lógica pasa a un servicio común, que usan el botón y el endpoint del API.

## 4. Paso 2 - Carga masiva de compañías (CSV)

### 4.1 Cómo funciona

1. **Descargar plantilla** desde la misma pantalla.
2. **Subir el CSV.** Se lee en memoria, sin guardarlo en disco.
3. **Validar:** se revisa cada fila **sin escribir nada** y se muestra una grilla con el resultado por fila.
4. **Crear:** crea solo las filas válidas, por tandas de 50 con barra de avance. Cada fila es una sola transacción: la compañía y su usuario van juntos, o no se crea ninguno.
5. **Resultado:** resumen de creadas, ya existentes y con error, con el detalle descargable. Las claves no se muestran ni se descargan.

### 4.2 Formato del CSV (una fila = una compañía y su usuario)

El CSV trae **todos los datos para crear la compañía**, incluido el código de acreedor. No se consulta el API de San Pablo durante la carga. Separador `;` o `,`, UTF-8 o ANSI (Excel).

| Columna | Obligatoria | Se guarda en |
|---------|-------------|--------------|
| `RUC` | Sí (11 dígitos) | Compañía |
| `RAZON_SOCIAL` | Sí | Compañía |
| `CODIGO_ENTIDAD` | Sí | Compañía |
| `TIPO_ENTIDAD_MEDICA` | Sí | Compañía |
| `CODIGO_ACREEDOR` | **Sí** | Compañía (sin él no se puede consultar ni liberar en SAP) |
| `CODIGO_CORRENTISTA`, `DIRECCION`, `TELEFONO`, `CELULAR` | No | Compañía |
| `EMAIL` | Sí | Usuario (donde llegan el acceso y los avisos) |
| `NOMBRES`, `APELLIDO_PATERNO` | Sí | Usuario |
| `APELLIDO_MATERNO`, `NUMERO_DOCUMENTO`, `CELULAR_USUARIO`, `CARGO` | No | Usuario |

El **login es el RUC** y el rol es `COMPANIA_MEDICA`. No hay columna de sede: la compañía es única y global, y la sede solo está en cada producción.

### 4.3 Reglas

- **Una carga por sede**, en corridas separadas (unas 300 filas por archivo; límite de 1.000 filas y 1 MB).
- **Compañía que ya existe** (por ejemplo, cargada desde otra sede): la fila se **omite** y se informa. No es un error. No se modifica nada ni se crea otro usuario. Si el archivo trae datos distintos, solo se muestra una advertencia.
- **Un solo usuario por compañía.** Usa el mismo `CODIGO_ENTIDAD` en todas sus sedes.
- Un código de entidad que ya pertenece a otro RUC, un RUC inactivo, un RUC repetido con datos distintos o un correo inválido quedan como error.
- **Reintento seguro:** se puede volver a subir el archivo corregido sin duplicar.
- **Al crear no se envía ningún correo.** El usuario queda con una clave aleatoria que nadie conoce.
- Queda `ID_CREADOR` del usuario que carga y una entrada en la bitácora por fila.

## 5. Paso 3 - Sincronizar cuentas bancarias

Pantalla nueva que busca las compañías **activas, con código de acreedor y sin ninguna cuenta bancaria activa**, le pide a SAP sus cuentas por el código de acreedor y las registra.

### 5.1 Cómo se usa

1. Lee el **aviso del catálogo de bancos** de la parte superior.
2. Ve la lista de compañías sin cuenta, con filtro por fecha de carga y búsqueda.
3. Marca a quiénes sincronizar y presiona **Sincronizar seleccionadas**.
4. Sigue el avance por tandas. Al final ve el resultado por compañía y puede **reintentar solo las que fallaron**.

### 5.2 Aviso del catálogo de bancos

| Situación | Aviso | Efecto |
|-----------|-------|--------|
| Catálogo con bancos | Informativo: "N bancos cargados. Una cuenta de un banco que no está en el catálogo no se crea" | Funciona |
| Catálogo vacío | Amarillo: "El catálogo de bancos está vacío" | El botón **Sincronizar** queda **bloqueado** |

Ambos traen el enlace **¿Cómo cargar los bancos?** hacia el paso 1.

### 5.3 Reglas y resultado por compañía

- **Banco que no está en el catálogo: la cuenta no se crea.** Se informa el motivo para cargar el banco y reintentar.
- **Banco excluido** (parámetro `SHM_EXCLUYE_BANCO`, hoy `BA020`): se omite.
- **Cuenta que ya existe:** se omite, no se duplica.
- Una respuesta "SAP sin cuentas" no es una falla.

| Resultado | Qué hacer |
|-----------|-----------|
| **Cuentas creadas** | Nada |
| **SAP sin cuentas** | Revisar el código de acreedor |
| **Banco no está en el catálogo** | Sincronizar bancos (o agregarlo a mano) y reintentar |
| **Banco excluido** | Nada, es lo esperado |
| **Varias cuentas activas** | Dejar una sola activa |
| **Error de conexión** | Reintentar |

**Regla del sistema que hay que tener presente:** para **solicitar una factura**, la compañía debe tener **una sola cuenta bancaria activa**. Con dos o más, la solicitud queda bloqueada. Por eso la pantalla marca las compañías que quedan con más de una cuenta.

### 5.4 Ritmo

Una consulta a SAP por compañía, con pausa de 200 ms, en tandas de 10. Si SAP falla 5 veces seguidas por una falla real, se detiene y se informa.

**Cambio de comportamiento:** el botón actual de sincronizar cuentas por compañía y la interfaz de producciones pasan a usar el mismo servicio, y dejan de crear cuentas cuyo banco no esté en el catálogo (hoy se crean sin banco).

## 6. Paso 4 - Enviar accesos (enlace para crear la contraseña)

Pantalla nueva que envía a cada compañía un **correo de bienvenida con un enlace para crear su propia contraseña**. Nadie recibe una clave escrita en el correo.

### 6.1 Cómo se usa

1. Ve la lista de compañías cargadas masivamente que **aún no recibieron su acceso**, con filtro por fecha de carga, estado y búsqueda.
2. Marca a quiénes enviar y ve la vista previa (compañía y correo de destino).
3. Presiona **Enviar**. El envío va por tandas de 10, con avance en pantalla.
4. Ve el resumen: enviados y con error (con el motivo). Puede **reintentar solo los que fallaron**.

Se puede cerrar la pantalla o perder la sesión: lo ya enviado queda marcado y al volver se retoma, sin repetir.

### 6.2 El correo

Asunto "Bienvenido al Portal de Honorarios - San Pablo". Trae el nombre del usuario, la razón social, el **usuario de ingreso (el RUC)** y el botón **Crear mi contraseña**. No lleva clave, adjuntos ni más enlaces. Indica que el enlace vence en 7 días y qué hacer si vence.

### 6.3 Reglas

| Tema | Regla |
|------|-------|
| Vigencia del enlace | 7 días (parámetro `CARGA_MASIVA_ENLACE_DIAS`). El enlace de "olvidé mi clave" sigue en 1 hora |
| Un solo uso | Al crear la contraseña el enlace deja de servir |
| Reenvío | Se puede reenviar a quien no lo usó o venció. El enlace anterior queda sin efecto |
| Quién entra a la lista | Usuarios creados por carga masiva, activos y con correo, que aún no activaron su acceso |
| Compañía en varias sedes | Recibe un solo correo |
| Ritmo | Tandas de 10 y pausa de 1.5 s entre correos (`CARGA_MASIVA_PAUSA_MS`). 400 correos tardan 10 a 15 minutos |
| Un correo que falla | No detiene el resto; queda para reintentar |
| Registro | `SHM_EMAIL_LOG` y bitácora de la compañía |

## 7. Paso 5 - Primer ingreso de la compañía

1. La compañía abre el enlace del correo y escribe su contraseña dos veces.
2. Ingresa con su **RUC** y esa contraseña, y entra directo (el sistema no le pide cambiarla otra vez).
3. Ya puede enviar sus comprobantes y revisar el estado de sus pagos.

**Cambio en una pantalla existente:** la pantalla de crear contraseña del Portal de Compañías se ajusta para el enlace de bienvenida (vigencia propia y entrada directa). Hoy el flujo de recuperar clave deja la clave como temporal incluso después de crearla.

---

## 8. Reglas comunes a todos los pasos

| Tema | Regla |
|------|-------|
| Quién puede usar las pantallas | Solo el rol administrador (por el menú) |
| Tandas y avance | Todo lo masivo va por tandas con avance en pantalla, y se puede retomar |
| Reintento | Seguro en todos los pasos: no duplica |
| Identificadores | Las pantallas identifican por GUID, no por ID interno |
| Auditoría | `ID_CREADOR` y bitácora en cada paso |
| **Ambientes de prueba** | En `DEV`, `TEST` o `QA` (`AppSettings:InstanceName`), los correos **no salen a las compañías**: van a `AppSettings:EmailsDemo`, con asunto **[PRUEBA]** y una franja que indica a quién habrían llegado. Cualquier otro valor se trata como producción |
| Carga sobre SAP | Una consulta a la vez, con pausa y límite de fallas seguidas |

## 9. Decisiones tomadas

| # | Tema | Decisión |
|---|------|----------|
| 1 | Forma de carga | Pantalla web en el Portal Administrativo |
| 2 | Volumen | Unas 300 compañías por sede, 13 sedes, un archivo por sede |
| 3 | Usuarios y login | Uno por compañía; el login es el RUC; rol `COMPANIA_MEDICA` |
| 4 | Datos de la compañía | Todos vienen en el CSV, incluido el código de acreedor |
| 5 | Compañía en varias sedes | Se crea una sola vez por RUC; si se envía otra vez, se omite y se informa |
| 6 | Código de entidad | El mismo en todas las sedes de la compañía |
| 7 | Acceso de las compañías | Se envía en un paso aparte, el día de la salida, y es un **enlace para crear la contraseña** (no una clave) |
| 8 | Vigencia del enlace | 7 días |
| 9 | Cuentas bancarias | Llegan de SAP; solo para compañías sin cuenta |
| 10 | Banco no catalogado | La cuenta no se crea |
| 11 | Catálogo de bancos | Se carga desde SAP con un botón en Bancos; catálogo vacío bloquea sincronizar cuentas |
| 12 | Quién ejecuta | TI o el administrador |
| 13 | Origen del listado | Lo entrega el área de TI de San Pablo |

## 10. Qué se construye

### 10.1 Controladores por función

Cada pantalla tiene su propio controlador. Los controladores solo reciben la petición y responden; la lógica va en servicios de la capa de aplicación y el acceso a datos en repositorios de la capa de infraestructura.

| # | Función | Portal | Controlador | Acciones | Vista | Estado |
|---|---------|--------|-------------|----------|-------|--------|
| 1 | Sincronizar bancos desde SAP | Administrativo | `BancoController` | `SincronizarSap` (POST), nueva. Ya existen `Index`, `GetList`, `Create`, `Edit`, `Delete` | `Views/Banco/Index.cshtml` (botón nuevo) | Ajuste |
| 1 | Sincronizar bancos desde SAP (API) | API | `SapInterfaceController` | `SincronizarBancos` (POST `sincronizar-bancos`), pasa a usar el servicio común | — | Ajuste |
| 2 | Carga masiva de compañías | Administrativo | `CargaMasivaCompaniaController` | `Index`, `DescargarPlantilla`, `Validar`, `CrearTanda` | `Views/CargaMasivaCompania/Index.cshtml` | **Hecho** |
| 3 | Sincronizar cuentas (pantalla nueva) | Administrativo | `SincronizarCuentasController` | `Index`, `EstadoCatalogo`, `Listar`, `SincronizarTanda` (el reintento usa la misma acción) | `Views/SincronizarCuentas/Index.cshtml` | Nuevo |
| 3 | Sincronizar cuentas de una compañía (botón actual) | Administrativo | `EntidadMedicaController` | `SincronizarCuentasBancarias`, pasa a usar el servicio común | `Views/EntidadMedica` | Ajuste |
| 3 | Cuentas al recibir producciones | Servicio | `ProduccionInterfaceService` (sin controlador) | Pasa a usar el servicio común | — | Ajuste |
| 4 | Enviar accesos | Administrativo | `EnvioAccesoController` | `Index`, `Listar`, `EnviarTanda` (el reintento usa la misma acción) | `Views/EnvioAcceso/Index.cshtml` | Nuevo |
| 5 | Crear contraseña desde el enlace | Compañías | `AuthController` | `RestablecerClave` (GET y POST), se ajusta para el enlace de bienvenida | `Views/Auth/RestablecerClave.cshtml` | Ajuste |

### 10.2 Servicios, correo y datos

| Paso | Servicio (capa de aplicación) | Repositorio / otros | Estado |
|------|-------------------------------|---------------------|--------|
| 1. Bancos | `SincronizacionBancosService` | Reutiliza `BancoService` y `SapApiService.GetBancosAsync` | **Hecho** |
| 2. Carga masiva | `CargaMasivaCompaniaService` | `CargaMasivaCompaniaRepository` | **Hecho** |
| 3. Cuentas | `SincronizacionCuentasService` | `SincronizacionCuentasRepository` (pendientes y conteo del catálogo); reutiliza `SapApiService.ConsultarCuentasBancariasAcreedorAsync` (distingue "sin cuentas" de una falla de SAP) | **Hecho** |
| 4. Accesos | `EnvioAccesoService` | `EnvioAccesoRepository`; método nuevo en `EmailService` y plantilla `Bienvenida.html` | **Hecho** |
| 5. Crear contraseña | `UsuarioService` | Se ajusta para el enlace con vigencia propia y la entrada directa | **Hecho** |

Los servicios y repositorios nuevos se registran en el `Program.cs` del portal que los usa.

**Parche SQL (en `db/parches/`):**
- Entradas de menú **Sincronizar cuentas** y **Enviar accesos**, con rol administrador. La de Carga masiva ya existe: `patch_20261120_menu_carga_masiva_companias.sql`.
- Columnas nuevas en `SHM_SEG_USUARIO`: fecha de envío de bienvenida y fecha en que creó su contraseña.
- Parámetros `CARGA_MASIVA_ENLACE_DIAS` y `CARGA_MASIVA_PAUSA_MS`.

## 11. Antes de la salida (con TI de San Pablo)

| # | Tema | Para qué |
|---|------|----------|
| 1 | **Probar la carga masiva en Oracle** con el archivo de 3 proveedores ficticios (ver 12) y limpiar después | Confirmar que crea bien compañía y usuario |
| 2 | Ejecutar **Sincronizar con SAP** en Bancos en cada ambiente | Sin catálogo no se crea ninguna cuenta |
| 3 | Revisar `SHM_EXCLUYE_BANCO` | Que no se omitan cuentas válidas |
| 4 | Probar Sincronizar cuentas con 1 o 2 acreedores reales | Ver qué devuelve SAP en el ambiente |
| 5 | Confirmar con SAP el volumen (unas 300 consultas por sede) | Que lo soporte |
| 6 | **Límite de envíos del servidor de correo** (por minuto, hora y día) | Ajustar la pausa y las tandas |
| 7 | **SPF, DKIM y DMARC** del dominio remitente, y cuenta remitente corporativa | Que el correo no caiga en correo no deseado |
| 8 | **Aviso previo a las compañías** de que recibirán un correo de acceso | Un correo inesperado parece phishing |
| 9 | **Prueba con 5 compañías reales** antes de enviar el resto | Confirmar que llega a la bandeja principal |
| 10 | Confirmar la vigencia de 7 días y aprobar el texto del correo | Cerrar el contenido |
| 11 | Ambientes y fecha de salida | Ordenar las cargas y los envíos por sede |

## 12. Documentos y archivos relacionados

| Qué | Dónde |
|-----|-------|
| Análisis y detalle de la carga masiva | [propuesta_solucion.md](propuesta_solucion.md) |
| Detalle del envío de accesos | [propuesta_envio_credenciales.md](propuesta_envio_credenciales.md) |
| Detalle de bancos y cuentas | [propuesta_sincronizar_cuentas.md](propuesta_sincronizar_cuentas.md) |
| Prototipo: carga masiva | [prototipo/carga_masiva_companias.html](prototipo/carga_masiva_companias.html) |
| Prototipo: enviar accesos | [prototipo/enviar_accesos.html](prototipo/enviar_accesos.html) |
| Prototipo: correo de bienvenida | [prototipo/correo_bienvenida.html](prototipo/correo_bienvenida.html) |
| Prototipo: sincronizar cuentas | [prototipo/sincronizar_cuentas.html](prototipo/sincronizar_cuentas.html) |
| CSV de prueba (3 proveedores ficticios) | [prueba_3_proveedores.csv](prueba_3_proveedores.csv) |
| Script para limpiar la prueba | `scripts/Limpiar-CargaMasivaPrueba.sql` |

Los documentos de detalle conservan el análisis de cada parte. **Si alguno difiere de este, vale este.**

## 13. Orden de implementación

1. **Probar la carga masiva en Oracle** (ya implementada) con los 3 proveedores ficticios y limpiar.
2. Botón **Sincronizar con SAP** en Bancos.
3. Servicio único de cuentas y pantalla **Sincronizar cuentas**.
4. Parche SQL, servicio y pantalla de **Enviar accesos**, con el correo de bienvenida.
5. Ajuste de la pantalla de crear contraseña del Portal de Compañías.
6. Guía de operación para TI, con la lista del punto 11.
7. Prueba integral en QA: bancos, carga, cuentas, envío (a correos demo) y primer ingreso.

## 14. Fuera de alcance

- Contactos adicionales de la compañía.
- Actualizar datos de una compañía que ya existe, o sus cuentas.
- Desactivar cuentas o bancos que SAP ya no tenga.
- Envío automático de accesos: siempre lo decide TI.

## 15. Parches SQL y orden de aplicación

Todos están en `db/parches/` y se pueden ejecutar más de una vez.

| Orden | Parche | Qué hace |
|-------|--------|----------|
| 1 | `patch_20261120_menu_carga_masiva_companias.sql` | Opción de menú **Carga masiva compañías** |
| 2 | `patch_20261122_menu_sincronizar_cuentas.sql` | Opción de menú **Sincronizar cuentas** |
| 3 | `patch_20261122_envio_accesos.sql` | Columnas `FECHA_ENVIO_BIENVENIDA` y `FECHA_ACTIVACION` en `SHM_SEG_USUARIO` y los parámetros `CARGA_MASIVA_ENLACE_DIAS` (7) y `CARGA_MASIVA_PAUSA_MS` (1500). **Aplicar antes de publicar Enviar accesos** |
| 4 | `patch_20261122_menu_envio_accesos.sql` | Opción de menú **Enviar accesos** |

Notas de implementación:
- Los usuarios "creados por carga masiva" se reconocen por la entrada de bitácora `CARGA_MASIVA` de su compañía y por tener login igual al RUC.
- El enlace de bienvenida usa el token de recuperación de clave del usuario (`TOKEN_RECUPERACION` y `FECHA_EXPIRACION_TOKEN`), con la vigencia del parámetro. Si el enlace vence, la compañía también puede usar «¿Olvidaste tu contraseña?» en la pantalla de ingreso.
- Si las columnas nuevas aún no existen, el cambio de contraseña desde el enlace **sigue funcionando**; solo se pierde la marca de activación.
- En un ambiente distinto de `PROD`, los correos de bienvenida van a `AppSettings:EmailsDemo` con asunto **[PRUEBA]**, igual que el servicio de pagos.
- Los portales Administrativo y API publican `SHM.AppApplication`, `SHM.AppDomain` e `SHM.AppInfrastructure`. El Portal de Compañías necesita publicarse también por el cambio en `UsuarioService`.
