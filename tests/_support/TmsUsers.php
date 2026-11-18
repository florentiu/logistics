<?php

namespace Tests\Support;

use CodeIgniter\Shield\Entities\User;
use CodeIgniter\Shield\Test\AuthenticationTesting;

/**
 * Utilizatori pentru testele HTTP (Shield). Folosește DatabaseTestTrait și FeatureTestTrait.
 * Cererile trimit și tokenul CSRF, ca din pagini.
 */
trait TmsUsers
{
    use AuthenticationTesting;

    protected $namespace = ['App', 'CodeIgniter\Shield', 'CodeIgniter\Settings'];

    /**
     * Fără utilizator rămas din testul de dinainte: sesiunea și serviciile
     * (inclusiv „auth”) sunt comune în același proces. Se apelează înainte de parent::setUp().
     */
    protected function freshAuth(): void
    {
        $_SESSION = [];
        $this->resetServices();
    }

    protected function createUser(string $group, string $email = 'test@example.com'): User
    {
        $users = auth()->getProvider();
        $user  = new User(['username' => strstr($email, '@', true), 'email' => $email, 'password' => 'o-parola-de-test-lunga']);
        $users->save($user);
        $user = $users->findById($users->getInsertID());
        $user->addGroup($group);

        return $user;
    }

    protected function loginAs(string $group): User
    {
        $user = $this->createUser($group, "{$group}@example.com");
        $this->actingAs($user);
        $this->withHeaders(['X-CSRF-TOKEN' => csrf_hash()]);

        return $user;
    }
}
