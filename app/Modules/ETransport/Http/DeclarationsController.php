<?php

namespace App\Modules\ETransport\Http;

use App\Http\Controllers\Controller;
use Illuminate\Http\Request;
use Symfony\Component\HttpFoundation\Response;
use Tms\ETransport\DeclarationException;
use Tms\ETransport\InvalidDeclaration;
use Tms\ETransport\TripDeclarations;
use Tms\ETransport\TripNotFound;
use ZipArchive;

/**
 * Declarațiile RO e-Transport pentru cursa unei dube (planul de azi).
 *
 * GET /etransport/{duba}/summary?date=Y-m-d         ce trebuie declarat (JSON)
 * GET /etransport/{duba}/xml/{comanda}?date=Y-m-d   declarația unei livrări (XML)
 * GET /etransport/{duba}/zip?date=Y-m-d[&only=required]  toate declarațiile cursei
 */
class DeclarationsController extends Controller
{
    public function summary(Request $request, TripDeclarations $declarations, string $vehicleId): Response
    {
        try {
            return $this->json($declarations->summary($vehicleId, $this->dayParam($request)));
        } catch (DeclarationException $e) {
            return $this->failure($e);
        }
    }

    public function xml(Request $request, TripDeclarations $declarations, string $vehicleId, string $orderNumber): Response
    {
        try {
            $file = $declarations->declaration($vehicleId, $orderNumber, $this->dayParam($request));
        } catch (DeclarationException $e) {
            return $this->failure($e);
        }

        return response($file['xml'], 200, ['Content-Type' => 'application/xml', 'Content-Disposition' => "attachment; filename=\"{$file['name']}\""]);
    }

    public function zip(Request $request, TripDeclarations $declarations, string $vehicleId): Response
    {
        try {
            $archive = $declarations->archive($vehicleId, $this->dayParam($request), $request->query('only') === 'required');
        } catch (DeclarationException $e) {
            return $this->failure($e);
        }

        $path = tempnam(sys_get_temp_dir(), 'etr');
        $zip  = new ZipArchive();
        $zip->open($path, ZipArchive::OVERWRITE);
        foreach ($archive['files'] as $name => $xml) {
            $zip->addFromString($name, $xml);
        }
        $zip->close();
        $content = file_get_contents($path);
        unlink($path);

        return response($content, 200, ['Content-Type' => 'application/zip', 'Content-Disposition' => "attachment; filename=\"{$archive['name']}\""]);
    }

    /** Duba fără cursă: 404 JSON; declarație care nu trece de schemă: 422 text; restul: 404 text. */
    private function failure(DeclarationException $e): Response
    {
        return match (true) {
            $e instanceof TripNotFound       => $this->json(['error' => $e->getMessage()], 404),
            $e instanceof InvalidDeclaration => response($e->getMessage(), 422, ['Content-Type' => 'text/plain; charset=UTF-8']),
            default                          => response($e->getMessage(), 404),
        };
    }
}
