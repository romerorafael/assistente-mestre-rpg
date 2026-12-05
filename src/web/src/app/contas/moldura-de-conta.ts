import { Component } from '@angular/core';

/**
 * Moldura comum às telas sem sessão (entrar e cadastro): à esquerda, o que o
 * assistente faz; à direita, o cartão com o conteúdo projetado pela tela.
 */
@Component({
  selector: 'app-moldura-de-conta',
  template: `
    <main class="entrada">
      <section class="apresentacao">
        <p class="marca">Assistente do Mestre</p>
        <p class="promessa">
          Consulta os seus livros e a sua campanha, e mostra a página de onde tirou cada resposta.
          Quem decide é você.
        </p>
      </section>
      <div class="cartao">
        <span class="fita" aria-hidden="true"></span>
        <ng-content />
      </div>
    </main>
  `,
})
export class MolduraDeConta {}
