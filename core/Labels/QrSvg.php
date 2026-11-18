<?php

namespace Tms\Labels;

use chillerlan\QRCode\Common\EccLevel;
use chillerlan\QRCode\Output\QRMarkupSVG;
use chillerlan\QRCode\QRCode;
use chillerlan\QRCode\QROptions;

/** Coduri QR ca SVG (vectorial, clar la print). */
final class QrSvg
{
    private ?QROptions $options = null;

    /** Câte un QRCode nou pentru fiecare cod: render() adaugă la datele de dinainte. */
    public function render(string $data): string
    {
        $this->options ??= new QROptions([
            'outputInterface'  => QRMarkupSVG::class,
            'outputBase64'     => false,
            'eccLevel'         => EccLevel::M,
            'addQuietzone'     => true,
            'quietzoneSize'    => 1,
            'svgAddXmlHeader'  => false,
            'drawLightModules' => false,
            'connectPaths'     => true,
        ]);

        return (new QRCode($this->options))->render($data);
    }
}
