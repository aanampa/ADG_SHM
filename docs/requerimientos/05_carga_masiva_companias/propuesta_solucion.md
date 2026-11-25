# Req 05 - Carga masiva de compañías médicas y usuarios: Propuesta de solución

> **Documento de detalle.** La propuesta final de todo el requerimiento está en [propuesta_final.md](propuesta_final.md). Si algo difiere, vale esa.

**Fecha:** 2026-11-20
**Estado:** Propuesta para validar

## 1. Requerimiento

Para la salida a producción hay que registrar compañías médicas y su usuario en forma masiva, a partir de un archivo CSV. Se plantearon dos opciones:

- **A.** Aplicación Windows Forms `SHM.AppWinUtilitario`: lee el CSV en una grilla y un botón crea los registros.
- **B.** Opción web en el Portal Administrativo: sube el CSV, lo muestra y un botón crea los registros.

## 2. Cómo se crea hoy una compañía y su usuario

| Paso | Cómo funciona hoy | Dónde |
|------|-------------------|-------|
| Compañía | Pantalla Entidad Médica, modal "Crear". Valida RUC único y código único, y llama a `CreateEntidadMedicaAsync` | `EntidadMedicaController.Create` (validaciones en el controlador) |
| Usuario externo | Pantalla de usuarios externos. Valida login único, genera clave aleatoria, la guarda con BCrypt, marca `FlagPasswordTemporal = 1` y, si se pide, envía el correo con las credenciales | `UsuarioService.CreateUsuarioExternoAsync` |
| Vínculo | El usuario externo lleva `IdEntidadMedica` y `IdRol` | `CreateUsuarioDto` |
| Cuentas bancarias | Se traen de SAP con el botón "Sincronizar cuentas" de cada compañía | `EntidadMedicaController.SincronizarCuentasBancarias` |

Dos puntos a tener en cuenta:
- Las validaciones de RUC y código únicos están en el **controlador**, no en el servicio. Una carga masiva tendría que repetirlas o moverlas al servicio.
- Crear la compañía y el usuario son dos operaciones separadas. En una carga masiva conviene que cada fila sea una sola transacción: si falla el usuario, no debe quedar la compañía sola.

## 3. Comparación

| Criterio | A. Windows Forms | B. Web en el Portal Administrativo |
|----------|------------------|-------------------------------------|
| Conexión a la base | La PC del operador necesita acceso directo a Oracle de producción y la cadena de conexión con usuario y clave | Usa la conexión del servidor, sin exponer nada |
| Reutilizar reglas existentes | Hay que referenciar las capas de aplicación, o duplicar la lógica | Reusa servicios, validaciones, bitácora y correo tal como están |
| Seguridad y auditoría | Fuera del control de acceso del portal | Protegida por login, rol y token antifalsificación; queda `ID_CREADOR` y bitácora |
| Distribución y mantenimiento | Proyecto nuevo (no está en la solución), hay que instalarlo y actualizarlo en cada PC | Se despliega con el portal |
| Envío de correo | Debe configurarse el SMTP en la PC | Usa la configuración que ya tiene el portal |
| Uso después de la salida | Poco probable | Sirve para futuras cargas |
| Cuándo gana | Si no se puede desplegar el portal antes de la carga | — |

## 4. Recomendación

**Opción B: pantalla web en el Portal Administrativo**, con una opción de menú y controlador nuevos. No toca las pantallas existentes. La A necesita dar acceso a la base de producción desde una PC y mantener un proyecto nuevo solo para una carga que se hace una vez.

## 5. Diseño de la opción B

### 5.1 Flujo

1. **Descargar plantilla:** el usuario baja el CSV de ejemplo desde la misma pantalla.
2. **Subir el CSV:** el archivo se lee en memoria, sin guardarlo en disco.
3. **Validar:** el sistema revisa cada fila **sin escribir nada en la base** y muestra una grilla con el resultado por fila: `OK` o el error.
4. **Crear:** un botón crea solo las filas válidas. Cada fila es una transacción: compañía y usuario juntos. Se procesa por tandas con avance en pantalla (ver 5.4).
5. **Resultado:** se muestra el resumen (creadas, omitidas, con error) y se puede descargar un CSV con el detalle de cada fila. Las claves **no** se muestran ni se descargan: se generan de nuevo al enviar las credenciales (ver 5.5).

### 5.2 Formato del CSV (una fila = una compañía y su usuario)

El CSV trae **todos los datos necesarios para crear la compañía**. No se consulta el API de San Pablo durante la carga: lo que está en el archivo es lo que se guarda.

**Una compañía puede trabajar con varias sedes**, pero en el sistema la compañía es única y global: no tiene relación con una sede (la sede solo está en cada producción). Por eso el CSV **no lleva columna de sede**.

**La carga se hace por sede, en varias corridas** (aprox. 300 compañías por archivo), no todas a la vez. Una compañía que trabaja con dos sedes aparecerá en el archivo de cada una. La primera vez se crea, y en la corrida de la segunda sede ya existe. Por eso "la compañía ya existe" es un caso **normal**, no un error (ver 5.3 y 5.4).

| Columna | Obligatoria | Se guarda en |
|---------|-------------|--------------|
| `RUC` | Sí (11 dígitos) | `SHM_ENTIDAD_MEDICA.RUC` |
| `RAZON_SOCIAL` | Sí | `RAZON_SOCIAL` |
| `CODIGO_ENTIDAD` | Sí | `CODIGO_ENTIDAD` |
| `TIPO_ENTIDAD_MEDICA` | Sí | `TIPO_ENTIDAD_MEDICA` |
| `CODIGO_ACREEDOR` | **Sí** | `CODIGO_ACREEDOR` (sin él no se puede consultar ni liberar en SAP) |
| `CODIGO_CORRENTISTA` | No | `CODIGO_CORRENTISTA` |
| `DIRECCION` | No | `DIRECCION` |
| `TELEFONO`, `CELULAR` | No | Datos de la compañía |
| `EMAIL` | Sí | `SHM_SEG_USUARIO.EMAIL` (donde llegan las credenciales y los avisos). El **login es el RUC** (decidido), no se pide en el CSV |
| `NOMBRES`, `APELLIDO_PATERNO`, `APELLIDO_MATERNO` | Sí / Sí / No | Datos del usuario |
| `NUMERO_DOCUMENTO`, `CELULAR_USUARIO`, `CARGO` | No | Datos del usuario |

El archivo se acepta con separador `;` o `,` y codificación UTF-8 (con o sin BOM). Excel en español guarda con `;`.

### 5.3 Validaciones

- RUC de 11 dígitos numéricos.
- **RUC que ya existe en la base** (cargada antes, por ejemplo desde otra sede): la fila se marca **"Ya existe, se omite"** y no es un error. No se modifica la compañía ni su usuario. Si el archivo trae datos distintos a los guardados (otro código de acreedor, otro código de entidad o razón social), se muestra una **advertencia** con la diferencia para que se revise, pero igual no se modifica nada.
- **RUC repetido dentro del mismo archivo:** si los datos coinciden, se toma una sola vez ("repetida, se omite"). Si difieren, la fila queda en error.
- Código de entidad que ya pertenece a **otro RUC** en la base: error (el código identifica a una sola compañía).
- Código de acreedor obligatorio, sin espacios, con longitud máxima de la columna y sin duplicados dentro del archivo. Es el código que San Pablo entrega como `CODIGO_SAP`; debe coincidir con el código del acreedor en SAP.
- Tipo de entidad médica existente en la tabla maestra.
- Formato de correo y longitudes máximas de cada campo.
- Límite de filas y de tamaño del archivo: se carga un archivo por sede, de unas 300 filas. Se propone un límite de 1.000 filas y 1 MB por archivo.

### 5.4 Reglas al crear

- **Volumen:** cada usuario requiere cifrar su clave (BCrypt), lo que toma una fracción de segundo. Para unas 300 filas por archivo el proceso puede tardar del orden de un minuto (estimación aproximada, a medir). Se procesa **por tandas** (por ejemplo, de 50 filas) con barra de avance, para que la petición no expire.
- **Clave:** aleatoria por usuario y marcada como temporal, como ya hace `CreateUsuarioExternoAsync`. No se registra en el log.
- **Compañía ya existente** (por ejemplo, creada en la corrida de otra sede): la fila se **omite** y se informa. No se modifica nada y **no se crea otro usuario**. El resumen separa "nuevas" de "ya existían".
- **Correo:** al crear **no se envía ningún correo** (decidido: se envía en un paso aparte, ver 5.5).
- **Auditoría:** `ID_CREADOR` del usuario que carga y una entrada en bitácora por fila creada.
- **Reintento:** como las filas ya creadas se omiten, se puede subir otra vez el mismo archivo corregido sin duplicar.

### 5.5 Envío de credenciales (paso aparte)

Se propone enviar las credenciales el día de la salida, no al crear, por el volumen de correos, para que la clave no se pierda si pasan semanas y para revisar los datos antes de avisar a las compañías.

- La clave se guarda cifrada y no se puede recuperar, así que este paso **genera una clave temporal nueva** para cada usuario y la envía por correo en ese momento. El usuario debe cambiarla en el primer ingreso (`FlagPasswordTemporal`).
- Solo se envía a los usuarios que **aún no recibieron credenciales**. Así, si el proceso falla a la mitad, se repite sin avisar dos veces a la misma compañía. Como las sedes se cargan en corridas separadas, una compañía que ya recibió sus credenciales por otra sede no vuelve a recibir correo.
- Se puede filtrar por **fecha de creación** para enviar solo a los usuarios de una corrida o de las sedes que salen en vivo ese día. Para saber a quién ya se le envió se evaluará reutilizar `SHM_EMAIL_LOG` (a verificar si alcanza o si hace falta una columna nueva).
- Se envía por tandas pequeñas, con avance y un resultado por usuario: enviado, sin correo o error.
- Los correos usan la misma plantilla de "nuevo usuario" que existe hoy.

### 5.8 Componentes

- `CargaMasivaCompaniaController` y vista con la grilla, en el Portal Administrativo.
- `CargaMasivaCompaniaService`, en la capa de aplicación. Reutiliza `EntidadMedicaService` y `UsuarioService`, y mueve a un solo lugar las validaciones de RUC y código únicos.
- Paso **Enviar credenciales** (ver 5.5), en la misma pantalla o en una opción propia.
- Opción **Sincronizar cuentas pendientes**: controlador y vista propios, y un servicio único de sincronización de cuentas con SAP (ver 5.6).
- Parche SQL en `db/parches/` para registrar las opciones en `SHM_SEG_OPCION` y asignarlas al rol administrador.
- No hay cambios en tablas.

### 5.6 Sincronización masiva de cuentas bancarias (opción aparte)


Las cuentas bancarias no van en el CSV: llegan desde SAP a partir del código de acreedor (hoy, de forma automática con cada producción o con el botón "Sincronizar cuentas" de cada compañía). Para no hacerlo compañía por compañía se agrega una opción de menú aparte, **Sincronizar cuentas pendientes**, que también sirve después de la carga.

1. **Selección:** compañías activas con código de acreedor y **sin ninguna cuenta bancaria activa**.
2. **Sincronización:** por cada una consulta a SAP, una por una, y registra las cuentas con la regla actual (omite las repetidas y los bancos de `SHM_EXCLUYE_BANCO`; resuelve el banco con el catálogo `SHM_BANCO`).
3. **Resultado:** una fila por compañía con las cuentas creadas, o el motivo: "SAP no devolvió cuentas", "banco no está en el catálogo", "error de conexión".
4. **Sin código de acreedor:** no se consultan, se listan aparte para corregirlas.
5. **Reintento seguro:** al tomar solo las compañías sin cuentas, se puede volver a ejecutar sin duplicar.
6. **Carga sobre SAP:** procesa en tandas y muestra el avance, porque son tantas llamadas como compañías.
7. **Opcional:** una casilla "incluir las que ya tienen cuentas" para traer cuentas nuevas. No es necesaria para la salida.

```sql
SELECT em.ID_ENTIDAD_MEDICA, em.RUC, em.RAZON_SOCIAL, em.CODIGO_ACREEDOR
  FROM SHM_ENTIDAD_MEDICA em
 WHERE em.ACTIVO = 1
   AND em.CODIGO_ACREEDOR IS NOT NULL
   AND NOT EXISTS (SELECT 1 FROM SHM_ENTIDAD_CUENTA_BANCO c
                    WHERE c.ID_ENTIDAD = em.ID_ENTIDAD_MEDICA AND c.ACTIVO = 1)
```

**Cambio interno:** la lógica de sincronizar cuentas hoy está duplicada (en `ProduccionInterfaceService` y en `EntidadMedicaController`). Se deja en un solo servicio que usen la interfaz de producciones, el botón actual y esta opción.

**Requisito previo:** el catálogo de bancos (`SHM_BANCO`) debe estar cargado antes de sincronizar, o las cuentas quedan sin banco.

### 5.7 Fuera de alcance

- **Contactos adicionales** de la compañía.

## 6. Decisiones

| # | Tema | Decisión |
|---|------|----------|
| 1 | Volumen y forma de carga | Unas 300 compañías por sede, 13 sedes. Se carga **un archivo por sede**, en corridas separadas, no todas a la vez |
| 2 | Usuarios | Uno por compañía |
| 3 | Login | El RUC |
| 4 | Credenciales | Se envían en un paso aparte, el día de la salida (**confirmado**) |
| 5 | Varias sedes | Una compañía puede estar en varias sedes; se crea una sola vez por RUC |
| 6 | Datos de la compañía | Todos vienen en el CSV, incluido el código de acreedor |
| 7 | Compañía que se envía otra vez (por otra sede) | **No se registra de nuevo**: se omite y se informa, sin modificar ni crear otro usuario. Si el archivo trae datos distintos, solo se muestra una advertencia |
| 8 | Código de entidad | La compañía usa el **mismo `CODIGO_ENTIDAD`** en todas sus sedes (**confirmado**) |
| 9 | Rol de los usuarios | `COMPANIA_MEDICA` ("Compañía médica"), existente en `SHM_SEG_ROL` |
| 10 | Origen del listado | Lo entrega el área de TI de San Pablo |
| 11 | Quién ejecuta | El área de TI o el administrador. La opción se asigna solo al rol administrador |

**Pendiente:** ambientes donde se ejecutará (pruebas y producción) y fecha de la salida, para ordenar la carga y el envío de credenciales.

## 8. Prototipo

[prototipo/carga_masiva_companias.html](prototipo/carga_masiva_companias.html). No guarda nada y usa datos de ejemplo. Se abre desde la carpeta del repositorio para que tome los estilos reales del Portal Administrativo. Muestra las tres opciones nuevas del menú (Carga masiva compañías, Enviar credenciales, Sincronizar cuentas) y los cuatro pasos de la carga: archivo, validación, creación con avance y resultado. La barra negra inferior salta entre pantallas.

## 9. Estado de la implementación (2026-11-20)

**Hecho:** la carga por CSV (pasos 1 a 4 del prototipo). Compila. Las validaciones se probaron con datos simulados; **falta probar contra Oracle**.

| Pieza | Archivo |
|-------|---------|
| Lectura del CSV, validaciones y creación | `SHM.AppApplication/Services/CargaMasivaCompaniaService.cs` |
| Acceso a datos (compañía y usuario en una sola transacción) | `SHM.AppInfrastructure/Repositories/CargaMasivaCompaniaRepository.cs` |
| Pantalla y endpoints (validar, crear por tandas, plantilla) | `CargaMasivaCompaniaController` y `Views/CargaMasivaCompania/Index.cshtml` |
| Opción de menú (rol administrador) | `db/parches/patch_20261120_menu_carga_masiva_companias.sql` |

**Detalles de la implementación**
- La compañía y el usuario se crean con **una sola conexión y una sola transacción**, sin transacciones distribuidas.
- El servidor **vuelve a validar** cada fila al crear; no confía en lo que envía el navegador.
- Se crea por tandas de 50 filas, con barra de avance.
- El usuario queda con una clave aleatoria que nadie conoce (la clave real se genera al enviar credenciales).
- Acepta `;` o `,`, UTF-8 o ANSI (Excel), y comillas.
- Una compañía inactiva con el mismo RUC se marca como error, para no duplicarla.
- El acceso a la opción se controla por el menú (rol administrador), como el resto de las pantallas.

**Pendiente**
- Probar contra Oracle y revisar el menú después de ejecutar el parche.
- Paso **Enviar credenciales**.
- Opción **Sincronizar cuentas pendientes**.
- Verificar si la columna `SHM_ENTIDAD_CUENTA_BANCO.ID_ENTIDAD` es la que une la cuenta con la compañía (consulta de 5.6).

## 7. Si finalmente se elige la opción A

Se recomienda que el Windows Forms **no acceda a Oracle directamente**, sino que llame a un endpoint del API REST con las mismas reglas. Eso reduce el riesgo de las credenciales de base de datos en una PC, pero obliga a construir ese endpoint, con lo que el trabajo supera al de la opción B.
