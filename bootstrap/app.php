<?php

use App\Http\Middleware\RequireModule;
use App\Http\Middleware\RequirePermission;
use Illuminate\Auth\AuthenticationException;
use Illuminate\Foundation\Application;
use Illuminate\Foundation\Configuration\Exceptions;
use Illuminate\Foundation\Configuration\Middleware;
use Illuminate\Http\Request;
use Illuminate\Support\Facades\Route;

return Application::configure(basePath: dirname(__DIR__))
    ->withRouting(
        commands: __DIR__.'/../routes/console.php',
        health: '/up',
        // routes/web.php: doar pe domeniile platformei. Paginile firmelor sunt în
        // routes/tenant.php (TenancyServiceProvider), pe domeniul fiecărei firme.
        using: function () {
            foreach (config('tenancy.central_domains') as $domain) {
                Route::middleware('web')->domain($domain)->group(base_path('routes/web.php'));
            }
        },
    )
    ->withMiddleware(function (Middleware $middleware): void {
        $middleware->alias(['permission' => RequirePermission::class, 'module' => RequireModule::class]);
    })
    ->withExceptions(function (Exceptions $exceptions): void {
        $exceptions->shouldRenderJsonWhen(
            fn (Request $request) => $request->is('api/*') || $request->expectsJson(),
        );
        // API fără sesiune: 401 cu mesajul pe care îl arată paginile (ele duc apoi la login)
        $exceptions->render(function (AuthenticationException $e, Request $request) {
            if ($request->is('api/*') || $request->expectsJson()) {
                return response()->json(['error' => 'Sesiunea a expirat. Autentifică-te din nou.'], 401);
            }
        });
    })->create();
