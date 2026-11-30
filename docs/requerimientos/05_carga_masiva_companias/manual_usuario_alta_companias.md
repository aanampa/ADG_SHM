# Manual de usuario: alta masiva de compañías médicas

**Sistema:** SHM - Sistema de Honorarios Médicos (Portal Administrativo)
**Dirigido a:** personal administrativo que da de alta a las compañías médicas
**Menú:** Mantenimiento

---

## 1. ¿De qué trata este proceso?

Cuando se incorpora un grupo de compañías médicas (por ejemplo, 400), no se registran una por una. Se hace en **4 pasos**, siempre en este orden:

| Paso | Qué se hace | Dónde (menú) | Resultado |
|------|-------------|--------------|-----------|
| 1 | Actualizar el catálogo de bancos con SAP | Mantenimiento → Bancos | Los bancos de SAP quedan en el sistema |
| 2 | Cargar el archivo de compañías | Mantenimiento → Carga Masiva Companias | Se crea cada compañía y su usuario (el login es el RUC) |
| 3 | Traer sus cuentas bancarias desde SAP | Mantenimiento → Sincronizar Cuentas | Cada compañía queda con su cuenta de pago |
| 4 | Enviar el correo con el enlace para crear la contraseña | Mantenimiento → Enviar Accesos | La compañía crea su contraseña y entra al portal |

**Importante**
- Al crear las compañías (paso 2) **no se envía ningún correo**. El aviso a las compañías recién sale en el paso 4, cuando usted lo decide.
- Cada pantalla trabaja **por tandas de 10**: puede procesar cientos de compañías sin que se cierre la sesión.
- Ninguna pantalla borra datos. Si algo sale mal, se corrige y se reintenta.

---

## 2. Antes de empezar

1. Tenga a mano el **archivo CSV** con las compañías (se descarga la plantilla en el paso 2).
2. Verifique que su usuario tenga las opciones del menú **Mantenimiento**. Si no ve alguna, pida a TI que la asignen y vuelva a iniciar sesión.
3. Confirme con TI que el sistema esté conectado a SAP.

---

## 3. Paso 1: Actualizar los bancos (Mantenimiento → Bancos)

**Para qué sirve:** las cuentas bancarias de las compañías solo se pueden crear si su banco existe en el catálogo del sistema. Este paso trae los bancos que faltan desde SAP.

**Cómo hacerlo**
1. Entre a **Mantenimiento → Bancos**.
2. Presione el botón **Sincronizar con SAP**.
3. Confirme. El sistema muestra un resumen: bancos en SAP, bancos nuevos creados y bancos que ya existían.

> **Captura 1.1 (pegar aquí):** la pantalla Bancos con el botón **Sincronizar con SAP** y, si es posible, el resumen que aparece al terminar.

**Notas**
- Solo **agrega** los bancos que faltan; no modifica ni borra los existentes.
- Conviene repetirlo cada vez que SAP incorpore bancos nuevos.
- Si el resultado dice que SAP no devolvió bancos, avise a TI y no continúe con el paso 3.

---

## 4. Paso 2: Cargar el archivo de compañías (Mantenimiento → Carga Masiva Companias)

**Para qué sirve:** crea de golpe las compañías y su usuario de acceso. **El login del usuario es el RUC de la compañía.**

### 4.1 Preparar el archivo
1. Presione **Descargar plantilla**.
2. Llénela en Excel y guárdela como **CSV** (separado por `;` o `,`).
3. Cada fila es una compañía con su usuario principal.

**Columnas** (las marcadas con * son obligatorias)

| Columna | Qué es |
|---------|--------|
| RUC* | 11 dígitos. Será el login del usuario |
| RAZON_SOCIAL* | Nombre de la compañía |
| CODIGO_ENTIDAD* | Código de la compañía en San Pablo. No puede repetirse entre RUC distintos |
| TIPO_ENTIDAD_MEDICA* | Tipo de compañía (según la plantilla) |
| CODIGO_ACREEDOR* | Código del acreedor en SAP. Con él se traen las cuentas bancarias |
| CODIGO_CORRENTISTA | Opcional. Se guarda pero no se usa en el sistema |
| DIRECCION, TELEFONO, CELULAR | Datos de contacto de la compañía (opcionales) |
| EMAIL* | Correo del usuario. A este correo llegará el enlace para crear la contraseña |
| NOMBRES*, APELLIDO_PATERNO* | Datos del usuario principal |
| APELLIDO_MATERNO, NUMERO_DOCUMENTO, CELULAR_USUARIO, CARGO | Datos opcionales del usuario |

**Contactos de la compañía** (puede registrar hasta 2; no son obligatorios). Las columnas del primero empiezan con `C1_` y las del segundo con `C2_`. Los contactos reciben copia de los correos que el sistema envía a la compañía, como el aviso de pago. No tienen usuario ni contraseña.

| Columna | Qué es |
|---------|--------|
| C1_NOMBRE, C2_NOMBRE | Nombre del contacto |
| C1_EMAIL, C2_EMAIL | Correo del contacto. **Obligatorio si puso el nombre**. Un solo correo por celda |
| C1_APELLIDO_PATERNO, C1_APELLIDO_MATERNO (igual con C2_) | Opcionales |
| C1_TELEFONO, C2_TELEFONO | Opcional. Máximo 10 caracteres |
| C1_CARGO, C2_CARGO | Opcional |

La fila queda con **Error** (no se crea la compañía) si:
- un contacto tiene nombre y no tiene correo;
- un contacto tiene algún dato y no tiene nombre;
- un correo está mal escrito o hay dos correos en la misma celda;
- los dos contactos tienen el mismo correo;
- un dato es demasiado largo (por ejemplo, un teléfono de más de 10 caracteres).

Reglas:
- Máximo de filas y tamaño: el que indica la pantalla (debajo del recuadro de carga).
- Si el correo ya lo usa otro usuario, **no se bloquea**: se crea igual y se muestra una advertencia.
- Si una compañía ya existe (por ejemplo, porque venía en el archivo de otra sede), **se omite y no se modifica**; tampoco se le agregan contactos.

> **Captura 2.1 (pegar aquí):** la pantalla inicial de Carga Masiva, con el recuadro para arrastrar el archivo y los botones **Descargar plantilla** y **Validar archivo**.

### 4.2 Validar el archivo
1. Arrastre el archivo al recuadro o haga clic para seleccionarlo.
2. Presione **Validar archivo**. **Todavía no se guarda nada.**
3. El sistema muestra un resumen y una tabla fila por fila:

| Resultado | Significado | ¿Se crea? |
|-----------|-------------|-----------|
| **Lista** | Todo correcto | Sí |
| **Advertencia** | Se crea, pero conviene revisar (por ejemplo, correo repetido) | Sí |
| **Existe** | La compañía ya estaba registrada | No (se omite) |
| **Error** | Falta un dato, formato inválido, código repetido, etc. El detalle explica el motivo | No |

> **Captura 2.2 (pegar aquí):** el resultado de la validación, con las cifras de arriba y la tabla (Fila, Resultado, RUC, Razón social, Detalle).

4. Si hay errores, presione **Descargar errores (CSV)**, corríjalos en su archivo y vuelva a cargarlo con **Cargar otro archivo**.

### 4.3 Crear las compañías
1. Cuando el resumen sea el esperado, presione **Crear**. El botón indica cuántas compañías se crearán.
2. Espere a que termine la barra de progreso. Se procesa por tandas; no cierre la ventana.
3. Al final aparece **Carga terminada** con: creadas, ya existían, con advertencia y con error.
4. Presione **Descargar resultado (CSV)** y guárdelo como constancia.

**Después de este paso las compañías existen, pero todavía no pueden entrar** (no tienen contraseña) ni tienen cuenta bancaria. Siga con los pasos 3 y 4.

---

## 5. Paso 3: Sincronizar las cuentas bancarias (Mantenimiento → Sincronizar Cuentas)

**Para qué sirve:** trae desde SAP la cuenta bancaria de cada compañía usando su código de acreedor. Sin cuenta, la compañía no puede solicitar el pago de una factura.

### 5.1 Qué verá al entrar
- Un **aviso azul** con la cantidad de bancos cargados en el catálogo.
- Un **aviso amarillo** si el catálogo está vacío. En ese caso la sincronización queda bloqueada: vuelva al **Paso 1**, sincronice los bancos y presione **Actualizar**.
- La lista de **compañías activas sin cuenta bancaria**, con su RUC, código de acreedor y fecha de carga.

> **Captura 3.1 (pegar aquí):** la lista de compañías sin cuenta, con los filtros y el botón **Sincronizar seleccionadas**.

### 5.2 Cómo hacerlo
1. Filtre si lo necesita: **Cargada desde**, **Cargada hasta** y **Buscar** (RUC o razón social). Use **Limpiar** para quitar los filtros.
2. Marque las compañías (o todas) y presione **Sincronizar seleccionadas**.
3. El sistema consulta SAP de a 10 compañías y muestra el avance. Puede presionar **Detener después de esta tanda** si necesita parar.
4. Al terminar verá el **Resultado por compañía**.

### 5.3 Cómo leer el resultado

> **Captura 3.2 (pegar aquí):** la pantalla **Resultado por compañía** al terminar la sincronización.

- **Con cuenta creada:** la compañía ya tiene su cuenta bancaria.
- **Requieren revisión:** por ejemplo, SAP no devolvió cuentas para ese acreedor, el **banco no está en el catálogo** (esa cuenta no se crea), o SAP devolvió **varias cuentas** y hay que elegir cuál usar. El detalle indica el motivo.
- **Con error (reintentar):** falla temporal de conexión con SAP. Presione **Reintentar los que fallaron**.

> Si el motivo es "Banco no está en el catálogo", vaya a **Bancos → Sincronizar con SAP** y luego reintente.

Para solicitar una factura, la compañía debe tener **exactamente una cuenta bancaria activa**. Las que queden en revisión se atienden una por una desde **Entidad Médica → Cuentas bancarias**.

---

## 6. Paso 4: Enviar los accesos (Mantenimiento → Enviar Accesos)

**Para qué sirve:** envía a cada compañía un correo de bienvenida con un **enlace para crear su propia contraseña**. No se envía ninguna clave por correo.

### 6.1 Qué verá al entrar
La lista de usuarios creados por carga masiva que aún **no han creado su contraseña**, con su estado:

| Estado | Significado |
|--------|-------------|
| **Sin enviar** | Aún no se le ha enviado el correo |
| **Enviado** | Se envió y la compañía todavía no crea su contraseña. Se muestra la fecha en que vence el enlace |
| **Enlace vencido** | El enlace ya no sirve (venció o fue reemplazado). Hay que reenviar |
| **Sin correo** | No tiene correo registrado. No se puede enviar; corríjalo en **Usuarios Externos** |

Las compañías que ya crearon su contraseña salen de la lista y se cuentan aparte.

> **Captura 4.1 (pegar aquí):** la lista con los filtros (Cargada desde, Cargada hasta, Estado, Buscar) y el botón **Enviar a seleccionadas**.

### 6.2 Cómo hacerlo
1. Filtre por **Estado = Sin enviar** (y por fecha de carga si lo necesita).
2. Marque las compañías y presione **Enviar a seleccionadas**. El sistema pide confirmación porque **avisa a las compañías**.
3. El envío va de a 10, con una pausa entre cada correo para no ser marcado como correo no deseado. Puede usar **Detener después de esta tanda**.
4. Al terminar verá el **Resultado del envío**: enviadas, con error y omitidas.

> **Captura 4.2 (pegar aquí):** la pantalla **Resultado del envío**. Si prefiere una sola captura para este paso, use la 4.1.

5. Si hubo errores, presione **Reintentar los que fallaron**.

**Recomendaciones**
- Antes de enviar a todas, pruebe con **5 compañías**.
- Avise por anticipado a las compañías que recibirán el correo.
- Si una compañía dice que no lo recibió: pídale que revise su carpeta de correo no deseado y, si no está, reenvíelo (el enlace anterior queda sin efecto).

### 6.3 Lo que hace la compañía
1. Recibe el correo **Bienvenida** y presiona el enlace (vale por 7 días).
2. Escribe y confirma su nueva contraseña.
3. Ya puede entrar al **Portal de Compañías Médicas** con su **RUC como usuario** y la contraseña creada.

---

## 7. Resumen rápido

1. **Bancos** → *Sincronizar con SAP*.
2. **Carga Masiva Companias** → *Descargar plantilla* → llenar → *Validar archivo* → corregir errores → *Crear*.
3. **Sincronizar Cuentas** → seleccionar → *Sincronizar seleccionadas* → revisar los que quedaron pendientes.
4. **Enviar Accesos** → seleccionar → *Enviar a seleccionadas* → *Reintentar los que fallaron*.

---

## 8. Preguntas frecuentes

**¿Puedo cargar el mismo archivo dos veces?**
Sí. Las compañías que ya existen se omiten y no se duplican.

**Me equivoqué en un dato de una compañía ya creada.**
La carga masiva no modifica compañías existentes. Corríjalo en **Entidad Médica**.

**Una compañía no tiene cuenta bancaria después del paso 3.**
Revise el motivo en el resultado: banco fuera del catálogo, varias cuentas en SAP o SAP sin cuentas para ese acreedor. Si SAP no tiene la cuenta, la compañía debe registrarla primero en SAP.

**La compañía no puede entrar.**
Revise en **Enviar Accesos** su estado: si está en *Sin enviar* o *Enlace vencido*, envíe el acceso. Si ya creó su contraseña, el login es el RUC.

**¿Dónde queda constancia de lo que hice?**
Cada carga, sincronización y envío queda en la bitácora del sistema con su usuario y fecha.

**Ambiente de pruebas.**
En ambientes que no son producción (DEV, TEST, QA), los correos **no llegan a las compañías**: se envían a los correos de prueba configurados, con el asunto **[PRUEBA]**.
