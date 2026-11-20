<?php

namespace App\Synthetic;

/**
 * Produsele firmelor din datele sintetice, ca în nomenclatorul unui ERP: codul (SKU),
 * denumirea, unitatea din depozit și cea pentru e-Transport, codul vamal (NC), cât
 * cântărește și cât costă o unitate și câte vin într-un ambalaj. Aceleași pentru
 * avize (Sosiri) și comenzi, ca ce intră în depozit să fie și ce se culege.
 */
final class Catalog
{
    /**
     * Cât se vinde pe săptămână din fiecare produs, în kg net: comenzile sintetice (cam
     * 320 pe săptămână, în medie 62 kg net) își împart greutatea în mod egal între
     * produse. Sosirile aduc atât, plus o rezervă, ca stocul să nu se golească.
     */
    public const WEEKLY_NET_KG = 2000;

    /** @var list<array{sku: string, name: string, unit: string, etUnit: string, cn: string, kg: float, lei: int, pack: int}> */
    public const PRODUCTS = [
        ['sku' => 'SKU-1001', 'name' => 'Tricouri din bumbac', 'unit' => 'BUC', 'etUnit' => 'H87', 'cn' => '61091000', 'kg' => 0.24, 'lei' => 32, 'pack' => 40],
        ['sku' => 'SKU-1002', 'name' => 'Prosoape din bumbac', 'unit' => 'BUC', 'etUnit' => 'H87', 'cn' => '63026000', 'kg' => 0.45, 'lei' => 28, 'pack' => 30],
        ['sku' => 'SKU-1010', 'name' => 'Încălțăminte sport', 'unit' => 'PER', 'etUnit' => 'PR', 'cn' => '64041100', 'kg' => 1.9, 'lei' => 120, 'pack' => 12],
        ['sku' => 'SKU-1020', 'name' => 'Caiete A4', 'unit' => 'BUC', 'etUnit' => 'H87', 'cn' => '48201030', 'kg' => 0.068, 'lei' => 20, 'pack' => 100],
        ['sku' => 'SKU-1030', 'name' => 'Săpun lichid 500 ml', 'unit' => 'BUC', 'etUnit' => 'H87', 'cn' => '34013000', 'kg' => 0.55, 'lei' => 9, 'pack' => 24],
        ['sku' => 'SKU-1031', 'name' => 'Pastă de dinți', 'unit' => 'BUC', 'etUnit' => 'H87', 'cn' => '33061000', 'kg' => 0.12, 'lei' => 9, 'pack' => 96],
        ['sku' => 'SKU-1040', 'name' => 'Veselă din plastic', 'unit' => 'SET', 'etUnit' => 'H87', 'cn' => '39241000', 'kg' => 0.3, 'lei' => 15, 'pack' => 12],
        ['sku' => 'SKU-1050', 'name' => 'Ventilator de birou', 'unit' => 'BUC', 'etUnit' => 'H87', 'cn' => '84145100', 'kg' => 2.6, 'lei' => 110, 'pack' => 4],
        ['sku' => 'SKU-1060', 'name' => 'Raft metalic', 'unit' => 'BUC', 'etUnit' => 'H87', 'cn' => '94032080', 'kg' => 14.0, 'lei' => 260, 'pack' => 2],
        ['sku' => 'SKU-1070', 'name' => 'Cutii carton 60×40', 'unit' => 'BUC', 'etUnit' => 'H87', 'cn' => '48191000', 'kg' => 0.4, 'lei' => 3, 'pack' => 50],
    ];
}
