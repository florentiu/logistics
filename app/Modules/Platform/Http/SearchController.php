<?php

namespace App\Modules\Platform\Http;

use App\Http\Controllers\Controller;
use App\Search\Search;
use Illuminate\Http\JsonResponse;
use Illuminate\Http\Request;

/**
 * GET /api/search?q=…  căutarea aplicației (Ctrl K), în modulele pornite pentru firmă:
 * { groups: [{ title, hits: [{ title, detail, hint, url }] }] }. Sub două caractere: nimic.
 */
class SearchController extends Controller
{
    public function __invoke(Request $request, Search $search): JsonResponse
    {
        $query = $request->query('q');

        return $this->json(['groups' => $search->find(is_string($query) ? $query : '')]);
    }
}
