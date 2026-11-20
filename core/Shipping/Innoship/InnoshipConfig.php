<?php

namespace Tms\Shipping\Innoship;

/**
 * Contul Innoship al firmei, pentru un transportator: cheia API, locația (depozitul
 * înregistrat în Innoship, de unde pleacă coletele) și, opțional, curierul și serviciul.
 * Fără curier, Innoship alege singur, după regulile din contul firmei.
 */
final readonly class InnoshipConfig
{
    public function __construct(
        public string $apiKey,
        public string $location,
        public ?int $courierId = null,
        public int $serviceId = 1,
        public string $apiUrl = 'https://api.innoship.com',
        public string $queryUrl = 'https://query.innoship.com',
    ) {
    }
}
