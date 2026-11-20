<?php

namespace Tms\Shipping\Gateway;

/** Eticheta (AWB-ul de lipit pe colet), cum o dă transportatorul: de obicei PDF A6. */
final readonly class LabelFile
{
    public function __construct(public string $content, public string $contentType = 'application/pdf', public string $filename = 'awb.pdf')
    {
    }
}
