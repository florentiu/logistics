<?php

namespace Tms\Labels;

use Tms\Orders\Order;
use Tms\Shared\UrlGenerator;

/** Foile unei comenzi, câte una pe colet, completate automat (cu adresa și codul QR al coletului). */
final readonly class LabelFactory
{
    public function __construct(private UrlGenerator $urls, private QrSvg $qr)
    {
    }

    /** @return list<ParcelLabel> */
    public function forOrder(Order $order, LabelTransport $transport, Sender $sender, string $date): array
    {
        $labels = [];
        foreach ($order->packages as $i => $package) {
            $n        = $i + 1;
            $link     = $this->urls->to("labels/parcel/{$order->number}/{$n}");
            $labels[] = ParcelLabel::sheet($order, $package, $n, $link, $this->qr->render($link), $transport, $sender, $date);
        }

        return $labels;
    }
}
