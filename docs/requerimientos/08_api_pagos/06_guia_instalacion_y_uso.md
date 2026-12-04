# Req 08 — Guía de instalación y uso: pago informado por HHMM

**Fecha:** 02/12/2026

> **Importante:** desarrollado y compilado, pero **sin probar contra Oracle ni con envío real de correos**. Instale primero en **pruebas** y complete la verificación antes de producción.

## 1. Qué cambia

| Antes | Ahora |
|---|---|
| SHM consultaba el pago en SAP | HHMM informa el pago y los descuentos por el API |
| Tesorería usaba "Sincronizar con SAP" | El botón ya no aparece |
| El portal mostraba solo datos básicos del pago | Muestra importes, descuentos y datos del depósito |
| El correo no mostraba importes | Muestra importes y descuentos; **un correo por compañía y sede** |

## 2. Antes de empezar

- Respaldo de la base de datos.
- Respaldo de las carpetas publicadas.
- Tener aplicados los parches anteriores (ver `docs/guia_instalacion_mejoras_20261120.md`).

## 3. Instalación

1. **Detener** el servicio de pagos.
2. Ejecutar el parche con el usuario del sistema:

| Parche | Resultado esperado |
|---|---|
| `db/parches/patch_20261202_pago_hhmm.sql` | 4 columnas, 1 tabla y 1 secuencia |

> Si en el ambiente ya se aplicó la versión anterior del parche (6 columnas), no se vuelve a ejecutar: **después de publicar**, eliminar las 2 sobrantes con `ALTER TABLE SHM_PRODUCCION DROP (PAGO_BANCO_DEPOSITO, PAGO_NUMERO_DEPOSITO);`

3. Publicar, **sin sobrescribir los `appsettings.json` del servidor**:

| Aplicación | Publicar |
|---|---|
| API | Sí |
| Portal Administrativo | Sí |
| Portal de Compañías | Sí |
| Servicio de pagos | Sí |

4. **Iniciar** el servicio de pagos.

## 4. Parámetros

No se crean parámetros nuevos. Verificar los valores, también en producción:

```sql
SELECT CODIGO, VALOR FROM SHM_PARAMETRO WHERE CODIGO LIKE 'SINCRONIZACION_PAGOS_%' ORDER BY CODIGO;
```

| Parámetro | Valor |
|---|---|
| `SINCRONIZACION_PAGOS_MARCAR_PAGADA` | `N` |
| `SINCRONIZACION_PAGOS_ACTIVO` | `S` para que el servicio envíe los avisos |
| `SINCRONIZACION_PAGOS_AVISO_ACTIVO` | `S` para enviar correos |
| `SINCRONIZACION_PAGOS_AVISO_DESDE` | Fecha de salida (`dd/MM/yyyy`), para no avisar pagos antiguos |

Fuera de producción los correos van a `AppSettings:EmailsDemo`.

## 5. Verificación

| # | Qué hacer | Qué debe pasar |
|---|---|---|
| 1 | Enviar un pago con `pruebas_api_pagos.http` sobre una factura en orden aprobada | Respuesta `OK` |
| 2 | Enviarlo otra vez | "Pago ya registrado sin cambios, obviado" |
| 3 | Abrir la factura en el Portal de Compañías | Sección **Datos del Pago** con importes y descuentos |
| 4 | Abrir el detalle de la producción en el Portal Administrativo | La misma sección |
| 5 | Abrir la orden de pago en Tesorería | Botón **Ver pago**; sin "Sincronizar con SAP" |
| 6 | Enviar el pago de la última factura pendiente de la orden | La orden queda **Pagada** |
| 7 | Revisar el log del servicio de pagos | "Aviso de pago: N factura(s) por avisar", sin consultas a SAP |
| 8 | Esperar la ejecución del servicio | Llega el correo con **PAGO REALIZADO**, importes y descuentos (revisarlo en Outlook) |
| 9 | En el detalle de producción, **Enviar aviso de pago** (reenvío) | Llega el mismo diseño |

## 6. Uso

- **HHMM** envía los pagos. No hay que registrarlos a mano.
- **Tesorería:** en la orden de pago, **Ver pago** muestra el detalle de cada factura.
- **Compañía médica:** en el detalle de su factura ve el monto pagado, los descuentos y la cuenta de depósito.
- Si HHMM corrige un pago, basta con que lo reenvíe. **No se anulan pagos.**

## 7. Si algo falla

| Síntoma | Revisar |
|---|---|
| El API responde `ER` | El `mensaje` de cada registro indica el motivo |
| La factura no muestra descuentos | Que el pago haya llegado por el API y que el parche esté aplicado |
| Sigue apareciendo "Sincronizar con SAP" | Que se haya publicado la versión nueva del Portal Administrativo |
| No llegan correos | `ACTIVO` y `AVISO_ACTIVO` en `S`; log del servicio |

## 8. Retroceso

Publicar las versiones anteriores y devolver los parámetros a sus valores previos. Las columnas y la tabla nuevas pueden quedar.
