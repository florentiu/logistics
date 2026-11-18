<?php

namespace Tms\ETransport;

final class TripNotFound extends DeclarationException
{
    public function __construct()
    {
        parent::__construct('Duba nu are cursă în planul de azi.');
    }
}
