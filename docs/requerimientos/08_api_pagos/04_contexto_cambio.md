
El sistema ya no usara la consulta SAP sino ahora esperaremos que nos informen los datos del pago y detalle de descuentos a travez del nuevo API.

# Actualmente como esta:
el servicio SHM.AppServicioPagos consulta todas las ordenes aprobadas y facturas, consulta a SAP y actualiza los campos del pago, luego envia una notificacion a la entidad medica.
tambien existe la opcion manual, desde la orden de pago hay el boton "Sincronizar SAP"

# Como deberia ser:
El sistema externo de HHMM informara los datos del pago a travez del nuevo API
EL API actualizara los datos del pago y registrara el detalle de los descuentos (nueva tabla)
El SHM.AppServicioPagos buscara todas las facturas en estado PAGADA y sin notificacion en PAGO_FECHA_NOTIFICACION, prepara el mail de notificación he informa a las compañias médicas, en la notificación se mostrara el detalle del pago de la factura (sub total, detraccion, igv, descuestos, total pagado, etc) y la lista de los descuentos

Front-End de compañia medica: Se debe mostrar el detalle del pago y la lista de descuentos aplicados
Front-End del sistema administrativo: Se debe mostrar el detalle del pago y la lista de descuentos aplicados
Front-End del sistema administrativo en OP: Se debe mostrar el detalle del pago y la lista de descuentos aplicados ( podria se un modal por cada factura)




