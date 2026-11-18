<?php

namespace Tms\Settings;

use Tms\Shared\Clock;

/** Setările firmei, salvate: citite peste valorile implicite, salvate, șterse, logo-ul. */
final readonly class SettingsStore
{
    public function __construct(private SettingsRepository $repository, private Clock $clock)
    {
    }

    public function load(): Settings
    {
        return Settings::fromArray($this->repository->load());
    }

    public function save(Settings $settings): void
    {
        $this->repository->save($settings->toArray());
    }

    /** Înapoi la valorile implicite (și fără logo). */
    public function reset(): void
    {
        $this->repository->delete();
    }

    /** Schimbă doar logo-ul ($file = numele fișierului salvat, '' = fără logo). */
    public function setLogo(string $file): void
    {
        $settings = $this->load();
        $version  = $file === '' ? 0 : $this->clock->now()->getTimestamp();

        $this->save($settings->withCompany($settings->company->withLogo($file, $version)));
    }
}
