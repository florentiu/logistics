<?php

namespace App\Modules\Shipping\Http;

use App\Http\Controllers\Controller;
use Illuminate\Http\JsonResponse;
use Illuminate\Http\Request;
use Tms\Shared\Secrets;
use Tms\Shipping\Innoship\InnoshipGateway;
use Tms\Shipping\ShippingService;

/**
 * POST /webhooks/innoship/{token}: Innoship trimite stările expedierilor (o listă, ca
 * la urmărire). Tokenul e al firmei (Secrets „webhook.innoship”); cu altul, 404.
 */
class InnoshipWebhookController extends Controller
{
    public const SECRET = 'webhook.innoship';

    public function __invoke(Request $request, Secrets $secrets, ShippingService $shipping, string $token): JsonResponse
    {
        $expected = $secrets->get(self::SECRET);
        if ($expected === null || ! hash_equals($expected, $token)) {
            return $this->json(['error' => 'Pagina nu există.'], 404);
        }
        $payload = json_decode($request->getContent(), true);
        $items   = is_array($payload) ? (array_is_list($payload) ? $payload : [$payload]) : []; // o listă sau o singură expediere

        return $this->json(['changed' => $shipping->apply(InnoshipGateway::updatesFrom($items))]);
    }
}
