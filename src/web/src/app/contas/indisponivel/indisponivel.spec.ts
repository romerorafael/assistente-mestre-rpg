import { TestBed } from '@angular/core/testing';
import { Router, provideRouter } from '@angular/router';
import { Indisponivel } from './indisponivel';

describe('Indisponivel', () => {
  async function tentarDeNovo(voltar?: string) {
    TestBed.configureTestingModule({ imports: [Indisponivel], providers: [provideRouter([])] });
    const fixture = TestBed.createComponent(Indisponivel);
    if (voltar !== undefined) {
      fixture.componentRef.setInput('voltar', voltar);
    }
    const navegar = vi.spyOn(TestBed.inject(Router), 'navigateByUrl').mockResolvedValue(true);
    await fixture.whenStable();

    fixture.nativeElement.querySelector('button').click();
    await fixture.whenStable();
    return { navegar, texto: fixture.nativeElement.textContent as string };
  }

  it('explica o problema e volta para a URL pedida, mantendo o convite', async () => {
    const { navegar, texto } = await tentarDeNovo('/cadastro?convite=abc');

    expect(texto).toContain('Confira se a API está rodando');
    expect(navegar).toHaveBeenCalledWith('/cadastro?convite=abc');
  });

  it.each([undefined, '//outro-site.com', 'https://outro-site.com'])(
    'volta para o início quando o destino é %s',
    async (voltar) => {
      const { navegar } = await tentarDeNovo(voltar);

      expect(navegar).toHaveBeenCalledWith('/');
    },
  );
});
