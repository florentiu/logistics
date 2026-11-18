<?php

namespace Tms\ETransport;

final class NothingToDeclare extends DeclarationException
{
    public function __construct()
    {
        parent::__construct('Nicio declarație de generat pentru cursa asta.');
    }
}
