<?php

namespace App\Modules\Platform\Http;

use App\Attention\AttentionCenter;
use App\Http\Controllers\Controller;
use Illuminate\Http\JsonResponse;

/**
 * GET /api/attention  ce e de rezolvat acum, din modulele pornite pentru firmă:
 * { items: [{ key, severity, severityTitle, title, detail, url }], counts: { critical, warning, info } }.
 */
class AttentionController extends Controller
{
    public function __invoke(AttentionCenter $attention): JsonResponse
    {
        $items = $attention->items();

        return $this->json(['items' => $items, 'counts' => AttentionCenter::counts($items)]);
    }
}
