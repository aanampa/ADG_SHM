# API de registro de pagos y descuentos — Estructura de entrada y respuesta

**Versión:** borrador · **Fecha:** 01/12/2026

## Endpoint

| Atributo | Valor |
|---|---|
| URL | `POST /api/ProduccionInterface/pagos` |
| Content-Type | `application/json` |
| Máximo por llamada | 1000 registros |

## 1. Request

El cuerpo es un **arreglo**. Cada elemento informa el pago de un comprobante, con sus descuentos.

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
      "descripcionBanco": "BANCO DE CREDITO DEL PERU",
      "numeroDeposito": "19100000000000",
      "mtoPago": 962.33,
      "numeroRetencion": null,
      "mtoRetencion": 0,
      "mtoDescuento": 1472.00
    },
    "descuentos": [
      {
        "tipoDescuento": "Dscto",
        "descripcionDescuento": "Descuentos de HHMM - Detracción Deudor",
        "mtoItem": 118.00,
        "numeroDocumento": "Dscto-650-0008799"
      },
      {
        "tipoDescuento": "Dscto",
        "descripcionDescuento": "Descuentos de HHMM - Factura de Venta",
        "mtoItem": 1062.00,
        "numeroDocumento": "Dscto-650-0008799"
      },
      {
        "tipoDescuento": "DT",
        "descripcionDescuento": "DETRACCION BANCARIA",
        "mtoItem": 292.00,
        "numeroDocumento": "DT--"
      }
    ]
  }
]
```

### 1.1 Objeto `liquidacion`

| Campo | Tipo | Obligatorio | Máx. | Descripción |
|---|---|---|---|---|
| `codigoSede` | string | Sí | | Código de la sede |
| `codigoLiquidacion` | string | Sí | 20 | Código de liquidación |
| `numeroLiquidacion` | string | Sí | 10 | Número de liquidación |
| `tipoEntidadMedica` | string | Sí | | `"1"` = compañía médica, `"0"` = médico |
| `codigoEntidad` | string | Sí | | Código de la entidad médica |
| `numeroComprobante` | string | Sí | 30 | Comprobante pagado, formato `TIPO-SERIE-NUMERO` |
| `flgEstado` | number | Sí | | Estado del pago. `6` = pagado; es el único valor aceptado |
| `numeroOperacion` | string | Sí | 50 | Número de operación bancaria |
| `fechaOperacion` | string | Sí | | Fecha de la operación, formato `dd/MM/yyyy` (por ejemplo `30/11/2026`) |
| `descripcionBanco` | string | No | 120 | Nombre del banco de la cuenta de la compañía médica |
| `numeroDeposito` | string | No | 120 | Número de la cuenta bancaria de la compañía médica en la que se realizó el pago |
| `mtoPago` | number | Sí | | Monto pagado. Mayor o igual a 0, hasta 2 decimales |
| `numeroRetencion` | string | No | 50 | Número del comprobante de retención. Puede ser `null` |
| `mtoRetencion` | number | No | | Monto de retención. `null` equivale a 0 |
| `mtoDescuento` | number | No | | Total de los descuentos. `null` equivale a 0. Debe ser igual a la suma de `mtoItem` |

### 1.2 Arreglo `descuentos`

Puede ir vacío (`[]`) si `mtoDescuento` es 0.

| Campo | Tipo | Obligatorio | Máx. | Descripción |
|---|---|---|---|---|
| `tipoDescuento` | string | Sí | 20 | Tipo de descuento (por ejemplo `Dscto`, `DT`) |
| `descripcionDescuento` | string | Sí | 300 | Descripción |
| `mtoItem` | number | Sí | | Monto. Mayor o igual a 0, hasta 2 decimales |
| `numeroDocumento` | string | No | 50 | Documento del descuento. Puede repetirse entre líneas |

### 1.3 Reglas

- Los montos se envían como número JSON con punto decimal, no como texto.
- Un comprobante (`numeroComprobante` dentro de una liquidación) no debe repetirse en el mismo envío.
- Si se vuelve a enviar el mismo comprobante, los datos nuevos reemplazan a los anteriores.
- Al registrar el pago, la factura queda en estado pagada. Solo se admiten facturas que estén en una orden de pago aprobada o que ya estén pagadas.

## 2. Response

### 2.1 Procesado (HTTP 200)

Se responde 200 aunque algunos registros tengan error. El resultado de cada registro está en `detalle`, en el mismo orden del envío.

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
      {
        "codigoSede": "14",
        "codigoEntidad": "1158",
        "codigoLiquidacion": "483331",
        "numeroLiquidacion": "2026110005",
        "numeroComprobante": "FA-E001-0007006",
        "estado": "OK",
        "mensaje": "Pago registrado con 3 descuento(s)"
      },
      {
        "codigoSede": "14",
        "codigoEntidad": "1158",
        "codigoLiquidacion": "483331",
        "numeroLiquidacion": "2026110005",
        "numeroComprobante": "FA-E001-0007007",
        "estado": "OK",
        "mensaje": "Pago actualizado con 2 descuento(s)"
      },
      {
        "codigoSede": "14",
        "codigoEntidad": "1202",
        "codigoLiquidacion": "483331",
        "numeroLiquidacion": "2026110005",
        "numeroComprobante": "FA-E001-0000125",
        "estado": "OK",
        "mensaje": "Pago ya registrado sin cambios, obviado"
      },
      {
        "codigoSede": "14",
        "codigoEntidad": "1303",
        "codigoLiquidacion": "483331",
        "numeroLiquidacion": "2026110005",
        "numeroComprobante": "FA-F001-0000088",
        "estado": "ER",
        "mensaje": "No se encontro la factura en la liquidacion indicada"
      }
    ]
  },
  "errors": []
}
```

### 2.2 Campos de la respuesta

| Campo | Tipo | Descripción |
|---|---|---|
| `isSuccess` | boolean | `true` si la llamada fue procesada |
| `message` | string | Mensaje general |
| `data` | object / null | Resultado (`null` en error de toda la llamada) |
| `errors` | array de string | Errores de toda la llamada; vacío si fue procesada |

**`data`**

| Campo | Tipo | Descripción |
|---|---|---|
| `cantidadCreados` | number | Pagos registrados por primera vez |
| `cantidadActualizados` | number | Pagos que reemplazaron a uno anterior |
| `cantidadObviados` | number | Pagos recibidos sin cambios |
| `cantidadErrores` | number | Registros con error |
| `totalProcesados` | number | Suma de las cuatro cantidades |
| `detalle` | array | Un elemento por cada registro recibido |

**Elemento de `detalle`**

| Campo | Tipo | Descripción |
|---|---|---|
| `codigoSede` | string | `codigoSede` recibido |
| `codigoEntidad` | string | `codigoEntidad` recibido |
| `codigoLiquidacion` | string | `codigoLiquidacion` recibido |
| `numeroLiquidacion` | string | `numeroLiquidacion` recibido |
| `numeroComprobante` | string | Comprobante recibido |
| `estado` | string | `OK` = procesado; `ER` = error, no se guardó |
| `mensaje` | string | Detalle del resultado o del error |

### 2.3 Mensajes de error por registro (`estado: "ER"`)

| Mensaje |
|---|
| `El campo {campo} es obligatorio` |
| `El campo {campo} excede la longitud maxima de {n} caracteres` |
| `fechaOperacion invalida: '{valor}'. Use el formato dd/MM/yyyy` |
| `fechaOperacion no puede ser una fecha futura` |
| `{campo} no puede ser negativo` |
| `{campo} admite como maximo 2 decimales` |
| `La suma de los descuentos ({suma}) no coincide con mtoDescuento ({valor})` |
| `Sede con codigo '{codigoSede}' no encontrada` |
| `Entidad medica con codigo '{codigoEntidad}' no encontrada` |
| `numeroComprobante '{valor}' no tiene el formato TIPO-SERIE-NUMERO` |
| `No se encontro la factura en la liquidacion indicada` |
| `Hay mas de una produccion para el comprobante indicado` |
| `La factura esta en estado {estado}; no admite registro de pago` |
| `La orden de pago de la factura no esta aprobada` |
| `flgEstado '{valor}' no corresponde a un pago; solo se acepta 6 (pagado)` |
| `Comprobante repetido en el envio` |

### 2.4 Errores de toda la llamada

No se procesa ningún registro.

| HTTP | Caso | Ejemplo de `errors` |
|---|---|---|
| 400 | Arreglo vacío | `["La coleccion de pagos no puede estar vacia"]` |
| 400 | JSON mal formado o tipo de dato incorrecto | `["El cuerpo de la solicitud no es un JSON valido: ..."]` |
| 400 | Más de 1000 registros | `["El maximo es 1000 registros por llamada"]` |
| 500 | Error interno | `["Detalle del error"]` |

```json
{
  "isSuccess": false,
  "message": "Error de validacion.",
  "data": null,
  "errors": ["La coleccion de pagos no puede estar vacia"]
}
```

## 3. Resumen de códigos HTTP

| Código | Significado |
|---|---|
| 200 | Llamada procesada; revisar `estado` de cada registro en `detalle` |
| 400 | Solicitud inválida; no se procesó ningún registro |
| 500 | Error interno del servidor |
