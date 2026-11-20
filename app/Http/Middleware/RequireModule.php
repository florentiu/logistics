<?php

namespace App\Http\Middleware;

use App\Modules\Modules;
use Closure;
use Illuminate\Http\Request;
use Symfony\Component\HttpFoundation\Response;

/**
 * Lasă cererea să treacă doar dacă modulul e pornit pentru firmă („module:planning”).
 * Un modul oprit nu există pentru firmă: 404, ca orice adresă necunoscută.
 */
class RequireModule
{
    public function __construct(private readonly Modules $modules)
    {
    }

    public function handle(Request $request, Closure $next, string $module): Response
    {
        if (! $this->modules->isEnabled($module)) {
            return $request->expectsJson() || $request->is('api/*')
                ? response()->json(['error' => 'Pagina nu există.'], 404)
                : abort(404);
        }

        return $next($request);
    }
}
