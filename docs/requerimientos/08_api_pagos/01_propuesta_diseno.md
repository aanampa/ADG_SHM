# Req 08 — API de registro de datos del pago y descuentos

**Estado:** propuesta de diseño (sin implementar) · **Fecha:** 30/11/2026

> **Reemplazada en parte (02/12/2026):** con el [contexto del cambio](04_contexto_cambio.md), las secciones de reglas, base de datos y relación con SAP ya no aplican. Rige el [diseño técnico](03_diseno_tecnico.md).

## 1. Objetivo

Permitir que el sistema externo HHMM informe a SHM los datos del pago de cada comprobante y el detalle de sus descuentos, enviando varios registros en una sola llamada.

## 2. Endpoint

| Atributo | Valor |
|---|---|
| URL | `POST /api/ProduccionInterface/pagos` |
| Content-Type | `application/json` |
| Autenticación | No requerida por ahora (igual que las otras APIs de interfaz, ver sección 9) |
| Máximo por llamada | 1000 registros |

Va en el mismo controlador que `/producciones` y `/liquidaciones`, y usa el mismo formato de respuesta.

## 3. JSON de entrada

Es un **arreglo**. Cada elemento tiene un `liquidacion` (el pago de **un comprobante**) y sus `descuentos`. Los nombres de campo siguen la misma nomenclatura que `/producciones` y `/liquidaciones` (camelCase, nombres completos, prefijo `mto` para importes). La trama original de HHMM usa otros nombres (`cod_sede`, `mto_pago`, …): HHMM debe adaptarla; la correspondencia está en la sección 12.

```json
[
  {
    "liquidacion": {
      "codigoSede": "14",
      "codigoLiquidacion": "483331",
      "numeroLiquidacion": "2026110005",
      "tipoEntidadMedica": "1",
      "codigoEntidad": "1158",
      "numeroComprobante": "FA-E001-0007006",
      "flgEstado": 6,
      "numeroOperacion": "0000001",
      "fechaOperacion": "30/11/2026",
      "descripcionBanco": "BBVA BANCO CONTINENTAL SOLES",
      "numeroDeposito": "9000001",
      "mtoPago": 962.33,
      "numeroRetencion": null,
      "mtoRetencion": 0,
      "mtoDescuento": 1472.00
    },
    "descuentos": [
      { "tipoDescuento": "Dscto", "descripcionDescuento": "Descuentos de HHMM - Detracción Deudor", "mtoItem": 118.00,  "numeroDocumento": "Dscto-650-0008799" },
      { "tipoDescuento": "Dscto", "descripcionDescuento": "Descuentos de HHMM - Factura de Venta",  "mtoItem": 1062.00, "numeroDocumento": "Dscto-650-0008799" },
      { "tipoDescuento": "DT",    "descripcionDescuento": "DETRACCION BANCARIA",                    "mtoItem": 292.00,  "numeroDocumento": "DT--" }
    ]
  }
]
```

### 3.1 Campos de `liquidacion`

| Campo | Tipo | Obligatorio | Máx. | Descripción |
|---|---|---|---|---|
| `codigoSede` | texto | Sí | | Código de la sede |
| `codigoLiquidacion` | texto | Sí | 20 | Código de liquidación |
| `numeroLiquidacion` | texto | Sí | 10 | Número de liquidación |
| `tipoEntidadMedica` | texto | Sí | | Tipo de entidad: `"1"` compañía médica, `"0"` médico |
| `codigoEntidad` | texto | Sí | | Código de la entidad médica |
| `numeroComprobante` | texto | Sí | 30 | Comprobante pagado, formato `TIPO-SERIE-NUMERO` |
| `flgEstado` | número | Sí | | Estado informado por HHMM (valores por confirmar) |
| `numeroOperacion` | texto | Sí | 50 | Número de operación bancaria |
| `fechaOperacion` | texto | Sí | | Fecha de la operación, `dd/MM/yyyy` |
| `descripcionBanco` | texto | Sí | 120 | Banco |
| `numeroDeposito` | texto | No | 120 | Número de depósito |
| `mtoPago` | decimal | Sí | | Monto pagado |
| `numeroRetencion` | texto | No | 50 | Número de comprobante de retención |
| `mtoRetencion` | decimal | No | | Monto de retención (nulo = 0) |
| `mtoDescuento` | decimal | No | | Total de descuentos (nulo = 0) |

> `fechaOperacion` usa `dd/MM/yyyy`, como el resto de las APIs de interfaz (que añaden la hora: `dd/MM/yyyy HH:mm:ss`). La trama original de HHMM trae `yyyy-MM-dd`: HHMM debe convertirla.

### 3.2 Campos de cada elemento de `descuentos`

La lista puede venir vacía si `mtoDescuento` es 0.

| Campo | Tipo | Obligatorio | Máx. | Descripción |
|---|---|---|---|---|
| `tipoDescuento` | texto | Sí | 20 | Tipo (`Dscto`, `DT`, …) |
| `descripcionDescuento` | texto | Sí | 300 | Descripción |
| `mtoItem` | decimal | Sí | | Monto |
| `numeroDocumento` | texto | No | 50 | Documento del descuento. **Puede repetirse** entre líneas |

## 4. Cómo se ubica la factura en SHM

| Dato recibido | Se compara con |
|---|---|
| `codigoSede` | Sede |
| `codigoEntidad` | Entidad médica |
| `tipoEntidadMedica` | Tipo de entidad de la producción |
| `codigoLiquidacion` y `numeroLiquidacion` | Código y número de liquidación (registrados por `/liquidaciones`) |
| `numeroComprobante` | Serie y número del comprobante |

- Una liquidación agrupa varias producciones, por eso `numeroComprobante` es necesario para identificar una sola.
- El número se compara **sin ceros a la izquierda** (`0007006` = `00007006`), porque el relleno puede diferir entre sistemas.
- Debe haber **exactamente una** coincidencia. Si no hay ninguna o hay más de una, el registro responde `ER`.

## 5. Validaciones y reglas

Cada registro se procesa por separado: un error no detiene a los demás.

| # | Regla | Si no cumple |
|---|---|---|
| 1 | Campos obligatorios y longitudes | `ER` |
| 2 | `fechaOperacion` válida y no futura | `ER` |
| 3 | Montos mayores o iguales a 0, con 2 decimales como máximo | `ER` |
| 4 | La suma de `mtoItem` es igual a `mtoDescuento` | `ER` |
| 5 | Sede, entidad y factura existen (sección 4) | `ER` |
| 6 | Estado de la factura: `FACTURA_ORDEN_PAGO` o `FACTURA_PAGADA` | `ER` |
| 7 | El mismo comprobante aparece dos veces en el envío | La segunda vez, `ER` |

**Reenvío:** si la factura ya tiene datos de pago:
- si lo recibido es **idéntico**, se omite (`OK`, obviado);
- si **cambió**, reemplaza al anterior (`OK`, actualizado). El anterior queda inactivo como historial.

Así HHMM puede reintentar sin duplicar y también corregir un dato.

**Atomicidad:** el pago y sus descuentos se guardan juntos. Si algo falla, no se guarda nada de ese registro.

## 6. Respuesta

### 6.1 Procesado (HTTP 200)

Se responde 200 aunque algunos registros tengan error. El resultado de cada uno está en `detalle`.

```json
{
  "isSuccess": true,
  "message": "Correcto.",
  "data": {
    "cantidadCreados": 1,
    "cantidadActualizados": 1,
    "cantidadObviados": 1,
    "cantidadErrores": 1,
    "totalProcesados": 4,
    "detalle": [
      { "codigoSede": "14", "codigoEntidad": "1158", "codigoLiquidacion": "483331", "numeroLiquidacion": "2026110005",
        "numeroComprobante": "FA-E001-0007006", "estado": "OK", "mensaje": "Pago registrado con 3 descuento(s)" },
      { "codigoSede": "14", "codigoEntidad": "1158", "codigoLiquidacion": "483331", "numeroLiquidacion": "2026110005",
        "numeroComprobante": "FA-E001-0007007", "estado": "OK", "mensaje": "Pago actualizado con 2 descuento(s)" },
      { "codigoSede": "14", "codigoEntidad": "1202", "codigoLiquidacion": "483331", "numeroLiquidacion": "2026110005",
        "numeroComprobante": "FA-E001-0000125", "estado": "OK", "mensaje": "Pago ya registrado sin cambios, obviado" },
      { "codigoSede": "14", "codigoEntidad": "1303", "codigoLiquidacion": "483331", "numeroLiquidacion": "2026110005",
        "numeroComprobante": "FA-F001-0000088", "estado": "ER", "mensaje": "No se encontro la factura en la liquidacion indicada" }
    ]
  },
  "errors": []
}
```

- Los contadores y los campos `estado` (`OK`/`ER`) y `mensaje` son los de las APIs actuales. Se agrega `cantidadActualizados`.
- `detalle` conserva el orden del envío.

### 6.2 Mensajes de error por registro

| Mensaje |
|---|
| `El campo {campo} es obligatorio` |
| `El campo {campo} excede la longitud maxima de {n} caracteres` |
| `fechaOperacion invalida: '{valor}'. Use el formato dd/MM/yyyy` |
| `fechaOperacion no puede ser una fecha futura` |
| `{campo} no puede ser negativo` / `{campo} admite como maximo 2 decimales` |
| `La suma de los descuentos ({suma}) no coincide con mtoDescuento ({valor})` |
| `Sede con codigo '{codigoSede}' no encontrada` |
| `Entidad medica con codigo '{codigoEntidad}' no encontrada` |
| `numeroComprobante '{valor}' no tiene el formato TIPO-SERIE-NUMERO` |
| `No se encontro la factura en la liquidacion indicada` |
| `Hay mas de una produccion para el comprobante indicado` |
| `La factura esta en estado {estado}; no admite registro de pago` |
| `Comprobante repetido en el envio` |

### 6.3 Errores de toda la llamada

| HTTP | Caso |
|---|---|
| 400 | Arreglo vacío, JSON mal formado, un tipo de dato incorrecto o más de 1000 registros |
| 500 | Error interno |

```json
{ "isSuccess": false, "message": "Error de validacion.", "data": null,
  "errors": ["La coleccion de pagos no puede estar vacia"] }
```

> **Nota técnica:** en las APIs actuales, un JSON con campos faltantes recibe la respuesta de error por defecto de ASP.NET y no este formato, porque el controlador usa `[ApiController]` sin configuración adicional (según el código; no probado). En el nuevo API, los obligatorios se validan por registro y los errores de lectura del JSON se devuelven con este formato.

## 7. Base de datos (propuesta)

Dos tablas nuevas, porque los descuentos son varios por pago y conviene conservar el historial. Ambas con los campos de auditoría estándar.

**`SHM_PRODUCCION_PAGO`** (un registro activo por factura)

| Columna | Tipo |
|---|---|
| `ID_PRODUCCION_PAGO` | NUMBER (PK) |
| `ID_PRODUCCION` | NUMBER (FK) |
| `NUMERO_COMPROBANTE` | VARCHAR2(30) |
| `FLG_ESTADO` | NUMBER |
| `NUMERO_OPERACION` | VARCHAR2(50) |
| `FECHA_OPERACION` | DATE |
| `DESCRIPCION_BANCO` | VARCHAR2(120) |
| `NUMERO_DEPOSITO` | VARCHAR2(120) |
| `MTO_PAGO`, `MTO_RETENCION`, `MTO_DESCUENTO` | NUMBER(15,2) |
| `NUMERO_RETENCION` | VARCHAR2(50) |

**`SHM_PRODUCCION_PAGO_DESCUENTO`**

| Columna | Tipo |
|---|---|
| `ID_PRODUCCION_PAGO_DESCUENTO` | NUMBER (PK) |
| `ID_PRODUCCION_PAGO` | NUMBER (FK) |
| `ORDEN` | NUMBER |
| `TIPO_DESCUENTO` | VARCHAR2(20) |
| `DESCRIPCION_DESCUENTO` | VARCHAR2(300 CHAR) |
| `MTO_ITEM` | NUMBER(15,2) |
| `NUMERO_DOCUMENTO` | VARCHAR2(50) |

Además: secuencias, índices por `ID_PRODUCCION` y por `ID_PRODUCCION_PAGO`, y un parche en `db/parches`.

También se registrarán en el log el JSON recibido y la respuesta, y en la bitácora de cada factura el registro o la actualización del pago, **sin importes**.

## 8. Relación con la sincronización de pagos con SAP

Hoy el servicio de pagos consulta a SAP y guarda los campos `PAGO_*` de la producción. Con esos datos envía el aviso a la compañía y, si está configurado, marca la factura como pagada. Esta API traería datos del mismo pago desde otra fuente.

| Opción | Qué hace la API | Efecto |
|---|---|---|
| **A** | Solo guarda en las tablas nuevas | Nada cambia en los procesos actuales |
| **B** | Además llena los campos `PAGO_*` y marca el estado como pagado | El servicio dejaría de consultar a SAP esas facturas. Si el aviso está encendido, enviaría el correo |

**Recomendación:** empezar por **A**. Pasar a B solo si se confirma que HHMM es la fuente oficial del pago, para que dos fuentes no se sobrescriban.

Correspondencia propuesta para B: `fechaOperacion` → `PAGO_FECHA`, `numeroOperacion` → `PAGO_NUMERO_OPERACION`, `descripcionBanco` → `PAGO_BANCO`, `numeroDeposito` → `PAGO_CUENTA_DEPOSITO`, `mtoPago` → `PAGO_MONTO_PAGADO`.

## 9. Seguridad

Por decisión actual, el endpoint **no tendrá autenticación**, igual que `/producciones` y `/liquidaciones`. Queda como mejora futura: el proyecto del API no tiene ningún mecanismo de autenticación y este endpoint recibe datos de pagos.

## 10. Fuera del alcance de esta etapa

Mostrar el pago y los descuentos en los portales, incluirlos en el correo o en reportes.

## 11. Puntos por confirmar

| # | Pregunta | Supuesto de la propuesta |
|---|---|---|
| 1 | ¿Qué significa `flgEstado = 6` y qué otros valores existen? ¿Alguno anula un pago? | Se guarda tal como llega, sin efecto |
| 2 | ¿`mtoPago` y los descuentos corresponden **solo** al comprobante de `numeroComprobante`? SAP indicó que agrupa varias facturas y descuenta sobre el total | Sí, son por comprobante |
| 3 | ¿Una factura puede tener más de un pago (pagos parciales)? | No; un nuevo envío reemplaza al anterior |
| 4 | ¿Se confirma que `mtoDescuento` incluye la detracción (`DT`)? En el ejemplo, 118 + 1062 + 292 = 1472 | Sí |
| 5 | ¿Se cumple que `mtoPago` + `mtoRetencion` + `mtoDescuento` = total de la factura? En el ejemplo daría 2434.33 | No se valida hasta confirmarlo |
| 6 | ¿HHMM puede informar pagos de facturas liquidadas que no tienen orden de pago en SHM? | No (regla 6) |
| 7 | ¿Qué valores puede tener el prefijo de `numeroComprobante` (`FA`, recibo por honorarios, …)? | Se cruza por serie y número; el prefijo se guarda |
| 8 | ¿Qué es `numeroDeposito`: número de depósito o cuenta de destino? | Número de depósito |
| 9 | Opción A o B de la sección 8 | A |

## 12. Correspondencia con la trama original de HHMM

| Trama HHMM | Campo del API |
|---|---|
| `liquidacion` / `descuentos` | `liquidacion` / `descuentos` |
| `cod_sede` | `codigoSede` |
| `cod_liqui` | `codigoLiquidacion` |
| `nro_liqui` | `numeroLiquidacion` |
| `flg_ciamedica` (número) | `tipoEntidadMedica` (texto: `"1"` compañía, `"0"` médico) |
| `cod_entidad` | `codigoEntidad` |
| `nro_cpm` | `numeroComprobante` |
| `flg_estado` | `flgEstado` |
| `num_operacion` | `numeroOperacion` |
| `fec_operacion` (`yyyy-MM-dd`) | `fechaOperacion` (`dd/MM/yyyy`) |
| `dsc_banco` | `descripcionBanco` |
| `num_deposito` | `numeroDeposito` |
| `mto_pago` | `mtoPago` |
| `num_retencion` | `numeroRetencion` |
| `mto_retencion` | `mtoRetencion` |
| `mto_descuento` | `mtoDescuento` |
| `tipo_cpd` | `tipoDescuento` |
| `dsc_cpd` | `descripcionDescuento` |
| `mto_cpd` | `mtoItem` |
| `nro_cpd` | `numeroDocumento` |
