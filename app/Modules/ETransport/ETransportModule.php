<?php

namespace App\Modules\ETransport;

use App\Modules\ETransport\Attention\DeclarationAttention;
use App\Modules\ETransport\Http\DeclarationsController;
use App\Modules\Module;
use Illuminate\Support\Facades\Route;

/** RO e-Transport: declarațiile ANAF (XML, arhivă) pentru cursele din plan. Nucleul: Tms\ETransport. */
final class ETransportModule extends Module
{
    public function id(): string
    {
        return 'etransport';
    }

    public function title(): string
    {
        return 'RO e-Transport';
    }

    public function requires(): array
    {
        return ['planning'];
    }

    public function routes(): void
    {
        Route::get('etransport/{vehicle}/summary', [DeclarationsController::class, 'summary']);
        Route::get('etransport/{vehicle}/xml/{order}', [DeclarationsController::class, 'xml']);
        Route::get('etransport/{vehicle}/zip', [DeclarationsController::class, 'zip']);
    }

    public function attention(): array
    {
        return [DeclarationAttention::class];
    }
}
