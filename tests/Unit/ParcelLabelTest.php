<?php

use PHPUnit\Framework\TestCase;
use Tests\Support\BuildsOrders;
use Tms\Labels\CorrectionForm;
use Tms\Labels\LabelField;
use Tms\Labels\LabelLevel;
use Tms\Labels\LabelTransport;
use Tms\Labels\ParcelLabel;
use Tms\Labels\Sender;
use Tms\Transport\Carrier;
use Tms\Transport\Method;
use Tms\Transport\OrderTransport;

/**
 * Foaia unui colet: corecturile, nivelurile lor și ce scrie la transport.
 *
 * @internal
 */
final class ParcelLabelTest extends TestCase
{
    use BuildsOrders;

    public function testFormTrimsAndChecksEachField(): void
    {
        $form = CorrectionForm::submit([
            'recipient.name' => '  Client Corectat  ',
            'date'           => 'mâine',
            'transport.stop' => '2a',
            'content.qty'    => '-1',
            'content.kg'     => '9,5',
            'notes'          => str_repeat('a', 200),
            'necunoscut'     => 'x',
        ]);

        $this->assertFalse($form->isValid());
        $this->assertSame([
            'date'           => 'Alege o dată.',
            'transport.stop' => 'Trebuie să fie un număr întreg.',
            'content.qty'    => 'Trebuie să fie un număr.',
        ], $form->errors);
        $this->assertSame('Client Corectat', $form->values['recipient.name']);
        $this->assertSame('9,5', $form->values['content.kg']);
        $this->assertSame(150, mb_strlen($form->values['notes']));
        $this->assertArrayNotHasKey('necunoscut', $form->values);
    }

    public function testCorrectionMarksOnlyWhatChangedAndKeepsTheOriginal(): void
    {
        $label  = $this->label();
        $edited = $label->with(['recipient.name' => 'Client A', 'notes' => 'Fragil', 'necunoscut' => 'x']);

        $this->assertSame(['notes'], $edited->edited); // destinatarul era deja „Client A”
        $this->assertSame('Fragil', $edited->get(LabelField::Notes));
        $this->assertSame('', $label->get(LabelField::Notes));       // foaia de la care am plecat nu se schimbă
    }

    public function testEveryCorrectableFieldIsOnTheSheet(): void
    {
        $label = $this->label();

        foreach (LabelField::cases() as $field) {
            $corrected = $label->with([$field->value => 'scris de mână']);

            $this->assertSame('scris de mână', $corrected->get($field), $field->value);
            $this->assertSame([$field->value], $corrected->edited, $field->value);
        }
        // foaia de la care am plecat a rămas cum era
        $this->assertSame(['', null, []], [$label->notes, $label->transport->stop, $label->edited]);
    }

    public function testOrderFieldsApplyToTheWholeOrderParcelFieldsToOneParcel(): void
    {
        $label = $this->label();

        $this->assertSame(LabelLevel::Comanda, LabelField::RecipientName->level());
        $this->assertSame(LabelLevel::Colet, LabelField::Notes->level());
        $this->assertSame('A', LabelLevel::Comanda->keyFor($label));
        $this->assertSame('A-01', LabelLevel::Colet->keyFor($label));
    }

    public function testTransportSaysHowTheParcelLeaves(): void
    {
        $transports = [
            OrderTransport::by(Method::Flota, ''),
            OrderTransport::byCarrier(new Carrier('curier', 'Curier', 16), ''),
            OrderTransport::by(Method::Neplanificat, ''),
            OrderTransport::tomorrow('16:00'),
            OrderTransport::unknown(),
        ];
        $labels = array_map(static fn (OrderTransport $t) => (new LabelTransport($t))->label(), $transports);

        $this->assertSame(['Mașina proprie', 'Curier', 'De planificat', 'Planul de mâine', '—'], $labels);
    }

    private function label(): ParcelLabel
    {
        $order = self::order('A', 'Brașov');

        return ParcelLabel::sheet(
            $order,
            $order->packages[0],
            1,
            'http://example.com/labels/parcel/A/1',
            '<svg/>',
            new LabelTransport(OrderTransport::byCarrier(new Carrier('curier', 'Curier', 16), '')),
            new Sender('Firma Test SRL', null, 'Str. Depozitului 7', 'București', 'București'),
            '2026-11-19',
        );
    }
}
