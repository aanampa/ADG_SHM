# Req 05 - Envío de acceso a las compañías cargadas masivamente (propuesta final)

> **Documento de detalle.** La propuesta final de todo el requerimiento está en [propuesta_final.md](propuesta_final.md). Si algo difiere, vale esa.

**Fecha:** 22/11/2026 · **Estado:** propuesta para aprobación, sin implementar

## 1. Qué se resuelve

La carga masiva crea la compañía y su usuario (login = RUC), pero el usuario queda con una clave aleatoria que nadie conoce y **no recibe ningún correo**. Falta el paso que les da acceso.

**Propuesta:** una pantalla nueva, **Enviar accesos**, que manda a cada compañía un correo de bienvenida con un **enlace para crear su propia contraseña**. Nadie recibe una clave escrita en el correo.

## 2. Cómo lo usa TI o el administrador

1. Entra a **Mantenimiento → Enviar accesos**.
2. Ve la lista de compañías cargadas masivamente que **aún no recibieron su acceso**. Puede filtrar por sede o fecha de carga.
3. Marca a quiénes enviar (o todas) y ve la vista previa: compañía, correo de destino.
4. Presiona **Enviar**. La pantalla envía por tandas de 10 y muestra el avance.
5. Al final ve el resumen: enviados y con error (con el motivo). Puede **reintentar solo los que fallaron**.

Se puede cerrar la pantalla o perder la sesión en cualquier momento: lo ya enviado queda marcado y al volver se retoma desde donde quedó, sin repetir.

## 3. Qué recibe la compañía

Correo de bienvenida, con asunto "Bienvenido al Portal de Honorarios - San Pablo":
- Saludo con el nombre del usuario y la razón social.
- Su **usuario de ingreso: el RUC**.
- Botón **Crear mi contraseña**, con el enlace al Portal de Compañías.
- Cuántos días tiene el enlace (7) y qué hacer si vence.
- No lleva clave, adjuntos ni más enlaces.

Al abrir el enlace, escribe su contraseña dos veces y queda lista para ingresar con su RUC.

## 4. Reglas

| Tema | Regla |
|------|-------|
| Vigencia del enlace | 7 días (parámetro `CARGA_MASIVA_ENLACE_DIAS`). El enlace de "olvidé mi clave" sigue en 1 hora |
| Un solo uso | Al crear la contraseña el enlace deja de servir |
| Reenvío | Se puede reenviar a quien no lo usó o venció. El enlace anterior queda sin efecto |
| Quién entra a la lista | Solo usuarios creados por carga masiva, activos y con correo. Quien ya creó su contraseña no vuelve a aparecer |
| Una compañía en varias sedes | Recibe un solo correo, aunque se haya cargado en varias corridas |
| Ritmo | Tandas de 10 y pausa de 1.5 segundos entre correos (parámetro `CARGA_MASIVA_PAUSA_MS`). 400 correos tardan unos 10 a 15 minutos |
| Falla de un correo | No detiene el resto. Queda como "con error" para reintentar |
| Después de crear la contraseña | Entra directo, sin que el sistema le pida cambiarla otra vez |
| Bitácora y registro | Cada envío queda en `SHM_EMAIL_LOG` y en la bitácora de la compañía |

## 5. Pruebas y ambientes

En un ambiente distinto de `PROD` (`DEV`, `TEST`, `QA`) los correos **no salen a las compañías**: van a los correos de `AppSettings:EmailsDemo`, con asunto **[PRUEBA]** y una franja que indica a quién habrían llegado. Es la misma regla que usa el servicio de pagos.

## 6. Qué se construye

| Pieza | Detalle |
|-------|---------|
| Parche SQL | Columnas nuevas en `SHM_SEG_USUARIO`: fecha de envío de bienvenida y fecha en que creó su contraseña. Dos parámetros (vigencia y pausa). Opción de menú **Enviar accesos** |
| Correo | Plantilla `Bienvenida.html` y método nuevo en el servicio de correo |
| Servicio | Lista de pendientes, generación del enlace con vigencia propia y envío por tandas |
| Portal Administrativo | Pantalla **Enviar accesos**, con lista, vista previa, avance y resultado |
| Portal de Compañías | Ajuste de la pantalla de crear contraseña para que el usuario nuevo entre directo y se marque su fecha |
| Guía | Pasos para el operador y la lista de verificación previa |

No se tocan las pantallas actuales.

## 7. Antes de la salida (con TI de San Pablo)

| # | Tema | Para qué |
|---|------|----------|
| 1 | **Límite de envíos del servidor de correo** (por minuto, hora y día) | Ajustar la pausa y las tandas, y que no bloqueen la cuenta |
| 2 | **SPF, DKIM y DMARC** del dominio remitente | Que el correo no caiga en correo no deseado |
| 3 | **Cuenta remitente** del dominio corporativo | Debe ser la misma que usa el portal hoy |
| 4 | **Aviso previo a las compañías** | Que sepan que recibirán un correo de acceso. Un correo inesperado parece phishing |
| 5 | **Prueba con 5 compañías reales** | Confirmar que llega a la bandeja principal antes de seguir con el resto |
| 6 | **Vigencia de 7 días** | Confirmar que es adecuada |
| 7 | **Texto del correo** | Aprobar el contenido final |

## 8. Orden de implementación

1. Parche SQL, plantilla del correo y servicio de envío.
2. Pantalla **Enviar accesos**.
3. Ajuste de la pantalla de crear contraseña.
4. Prueba con los 3 proveedores ficticios y `EmailsDemo`.
5. Guía de operación.

## 9. Qué no incluye

- Envío automático: el acceso se envía solo cuando TI lo decide, el día de la salida de cada sede.
- Recuperar acceso a quien perdió el enlace: se resuelve con el reenvío desde la misma pantalla.
- Sincronizar cuentas bancarias (opción pendiente aparte del Req 05).
