<?php

namespace App\Modules\History\Infrastructure;

use DateTimeImmutable;
use Illuminate\Database\ConnectionInterface;
use Tms\History\Action;
use Tms\History\Entry;
use Tms\History\HistoryRepository;
use Tms\Shared\Actor;

/** Istoricul acțiunilor, în tabela history a firmei (detaliile ca JSON). */
final class DbHistoryRepository implements HistoryRepository
{
    private const AT = 'Y-m-d H:i:s';

    public function __construct(private readonly ConnectionInterface $db)
    {
    }

    public function add(Entry $entry): void
    {
        $this->db->table('history')->insert([
            'at'        => $entry->at->format(self::AT),
            'user_id'   => $entry->actor->id,
            'user_name' => $entry->actor->name,
            'action'    => $entry->action->value,
            'subject'   => $entry->subject,
            'details'   => json_encode($entry->details, JSON_UNESCAPED_UNICODE | JSON_THROW_ON_ERROR),
        ]);
    }

    public function between(DateTimeImmutable $from, DateTimeImmutable $to, ?string $search = null): array
    {
        $query = $this->db->table('history')
            ->where('at', '>=', $from->format(self::AT))
            ->where('at', '<', $to->format(self::AT))
            ->orderByDesc('at')->orderByDesc('id');

        $search = trim((string) $search);
        if ($search !== '') {
            $query->whereRaw("LOWER(subject) LIKE ? ESCAPE '!'", ['%' . addcslashes(mb_strtolower($search), '!%_') . '%']);
        }

        $entries = [];
        foreach ($query->get() as $row) {
            $action  = Action::tryFrom((string) $row->action);
            $details = json_decode((string) $row->details, true);
            if ($action !== null && is_array($details)) {
                $entries[] = new Entry(
                    new DateTimeImmutable((string) $row->at),
                    new Actor($row->user_id !== null ? (int) $row->user_id : null, (string) $row->user_name),
                    $action,
                    (string) $row->subject,
                    $details,
                );
            }
        }

        return $entries;
    }
}
