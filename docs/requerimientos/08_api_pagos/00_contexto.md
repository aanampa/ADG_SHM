# API registro de datos del pago y descuentos

- Se va a desarrollar un nuevo API que permitira al sistema externo HHMM nos informen los datos del pago y sus descuentos (nuevo)
- El api debe de poder recibir varias liquidaciones con sus descuentos 
- Asi como hay el api de producción y liquidaciones que tiene datos de status de errores o cuando se ejecuto satisfactoriamente plantea una estructura el json que recibira el nuevo api y su respuesta.

## Extracto de la trama json con los datos del pago y descuento:

{
  "liquidacion": {
    "cod_sede": "14",
    "cod_liqui": "483331",
    "nro_liqui": "2026110005",
    "flg_ciamedica": 1,
    "cod_entidad": "1158",
    "nro_cpm": "FA-E001-0007006",
    "flg_estado": 6,
    "num_operacion": "0000001",
    "fec_operacion": "2026-11-30",
    "dsc_banco": "BBVA BANCO CONTINENTAL SOLES",
    "num_deposito": "9000001",
    "mto_pago": 962.33,
    "num_retencion": null,
    "mto_retencion": 0,
    "mto_descuento": 1472.00
  },
  "descuentos": [
    {
      "tipo_cpd": "Dscto",
      "dsc_cpd": "Descuentos de HHMM - Detracción Deudor",
      "mto_cpd": 118.00,
      "nro_cpd": "Dscto-650-0008799"
    },
    {
      "tipo_cpd": "Dscto",
      "dsc_cpd": "Descuentos de HHMM - Factura de Venta",
      "mto_cpd": 1062.00,
      "nro_cpd": "Dscto-650-0008799"
    },
    {
      "tipo_cpd": "DT",
      "dsc_cpd": "DETRACCION BANCARIA",
      "mto_cpd": 292.00,
      "nro_cpd": "DT--"
    }
  ]
}

