
import { Component, inject, signal, ChangeDetectionStrategy } from '@angular/core';
import { FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { QuoteRequest } from './quote-request';
import { QuoteService } from './quote.service';
import catalog from '../assets/vehicle-catalog.json';

@Component({
  selector: 'foton-root',
  standalone: true,
  imports: [ReactiveFormsModule],
  templateUrl: './app.component.html',
  changeDetection: ChangeDetectionStrategy.Eager,
  styleUrl: './app.component.css'
})
export class AppComponent {
  private readonly formBuilder = inject(FormBuilder);
  private readonly quoteService = inject(QuoteService);

  readonly brands = [...catalog.brands].sort((a, b) => Math.max(...b.models.map(m => m.popularity ?? -1)) - Math.max(...a.models.map(m => m.popularity ?? -1)) || a.name.localeCompare(b.name, 'pt-BR'));
  readonly sending = signal(false);
  readonly submitted = signal(false);
  readonly error = signal('');

  readonly quoteForm = this.formBuilder.nonNullable.group({
    name: ['', [Validators.required, Validators.minLength(3)]],
    phone: ['', [Validators.required, Validators.minLength(10)]],
    email: ['', [Validators.required, Validators.email]],
    city: ['', [Validators.required, Validators.minLength(2)]],
    postalCode: ['', [Validators.required, Validators.pattern(/^[0-9]{5}-?[0-9]{3}$/)]],
    vehicleMake: ['', [Validators.required]],
    vehicleModel: ['', [Validators.required]],
    otherMake: [''],
    otherModel: [''],
    electricalSupplyType: ['biphasic-220' as QuoteRequest['electricalSupplyType'], [Validators.required]],
    propertyType: ['residence' as QuoteRequest['propertyType'], [Validators.required]],
    message: ['']
  });

  get models() {
    return [...(this.brands.find(brand => brand.name === this.quoteForm.controls.vehicleMake.value)?.models ?? [])]
      .sort((a, b) => (b.popularity ?? -1) - (a.popularity ?? -1) || a.name.localeCompare(b.name, 'pt-BR'));
  }

  onMakeChange(): void {
    this.quoteForm.controls.vehicleModel.setValue('');
    this.quoteForm.controls.otherMake.setValue('');
    this.quoteForm.controls.otherModel.setValue('');
  }

  submitQuote(): void {
    this.error.set('');
    this.submitted.set(false);

    const raw = this.quoteForm.getRawValue();
    this.quoteForm.controls.otherMake.setValidators(raw.vehicleMake === "other" ? [Validators.required, Validators.pattern(/.*\S.*/), Validators.maxLength(120)] : []);
    this.quoteForm.controls.otherModel.setValidators(raw.vehicleModel === "other" ? [Validators.required, Validators.pattern(/.*\S.*/), Validators.maxLength(120)] : []);
    this.quoteForm.controls.otherMake.updateValueAndValidity();
    this.quoteForm.controls.otherModel.updateValueAndValidity();
    if (this.quoteForm.invalid) {
      this.quoteForm.markAllAsTouched();
      this.error.set("Confira os campos indicados acima.");
      return;
    }

    this.sending.set(true);
    const { otherMake, otherModel, ...request } = raw;
    this.quoteService.createQuote({ ...request, postalCode: raw.postalCode.replace("-", ""),
      vehicleMake: raw.vehicleMake === "other" ? otherMake.trim() : raw.vehicleMake,
      vehicleModel: raw.vehicleModel === "other" ? otherModel.trim() : raw.vehicleModel }).subscribe({
      next: () => {
        this.sending.set(false);
        this.submitted.set(true);
        this.quoteForm.reset({
          vehicleMake: '', vehicleModel: '', otherMake: '', otherModel: '', postalCode: '',
          electricalSupplyType: 'biphasic-220',
          propertyType: 'residence',
          message: ''
        });
      },
      error: () => {
        this.sending.set(false);
        this.error.set('Não foi possível enviar agora. Tente novamente em instantes.');
      }
    });
  }
}
