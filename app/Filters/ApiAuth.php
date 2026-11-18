<?php

namespace App\Filters;

use CodeIgniter\Filters\FilterInterface;
use CodeIgniter\HTTP\RequestInterface;
use CodeIgniter\HTTP\ResponseInterface;

/**
 * Autentificarea pentru API (/api/*): în loc de redirecționare spre login,
 * răspunde cu JSON, ca paginile să poată reacționa.
 *
 *   401: nu ești autentificat (sau sesiunea a expirat)
 *   403: îți lipsește permisiunea cerută, de ex. 'filter' => 'apiauth:setari.schimba'
 */
class ApiAuth implements FilterInterface
{
    public function before(RequestInterface $request, $arguments = null)
    {
        $auth = auth('session')->getAuthenticator();

        if (! $auth->loggedIn()) {
            return service('response')->setStatusCode(401)->setJSON(['error' => 'Sesiunea a expirat. Autentifică-te din nou.']);
        }

        $user = $auth->getUser();
        if ($user->isBanned()) {
            $auth->logout();

            return service('response')->setStatusCode(401)->setJSON(['error' => lang('Auth.logOutBannedUser')]);
        }
        if (setting('Auth.recordActiveDate')) {
            $auth->recordActiveDate();
        }

        foreach ($arguments ?? [] as $permission) {
            if (! $user->can($permission)) {
                return service('response')->setStatusCode(403)->setJSON(['error' => 'Doar un administrator poate face asta.']);
            }
        }

        return null;
    }

    public function after(RequestInterface $request, ResponseInterface $response, $arguments = null)
    {
        return null;
    }
}
