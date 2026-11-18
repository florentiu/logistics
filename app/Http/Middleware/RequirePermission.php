<?php

namespace App\Http\Middleware;

use Closure;
use Illuminate\Http\Request;
use Illuminate\Support\Facades\Gate;
use Symfony\Component\HttpFoundation\Response;

/**
 * Cere o permisiune (Gate), de ex. 'permission:setari.schimba'. În API răspunde
 * cu JSON (403), ca paginile să poată arăta mesajul.
 */
class RequirePermission
{
    public function handle(Request $request, Closure $next, string ...$permissions): Response
    {
        foreach ($permissions as $permission) {
            if (Gate::denies($permission)) {
                return $request->expectsJson() || $request->is('api/*')
                    ? response()->json(['error' => 'Doar un administrator poate face asta.'], 403)
                    : abort(403, 'Doar un administrator poate face asta.');
            }
        }

        return $next($request);
    }
}
