<?php

/*
| Modulele platformei (app/Modules/<Nume>). Un modul nou: clasa lui aici.
| Ordinea contează doar pentru pagina principală (primul modul pornit care are una).
| Ce module are o firmă: php artisan tms:module <firma> (implicit, toate).
*/

return [
    App\Modules\Platform\PlatformModule::class,
    App\Modules\Inbound\InboundModule::class,
    App\Modules\Warehouse\WarehouseModule::class,
    App\Modules\Orders\OrdersModule::class,
    App\Modules\Planning\PlanningModule::class,
    App\Modules\Fleet\FleetModule::class,
    App\Modules\Labels\LabelsModule::class,
    App\Modules\ETransport\ETransportModule::class,
    App\Modules\Shipping\ShippingModule::class,
    App\Modules\History\HistoryModule::class,
];
