import { LivroResposta } from '../api/models';

export type TomDoAviso = 'neutro' | 'atencao' | 'erro';

export interface DescricaoDaSituacao {
  /** Texto curto da situação ("Na fila", "Pronto"...). */
  rotulo: string;
  tom: TomDoAviso;
  /** Explicação para o mestre, quando há algo a saber. */
  aviso: string | null;
  /** Ainda vai mudar: a tela continua consultando a API. */
  emAndamento: boolean;
}

/** Traduz a situação do processamento em textos para o mestre. */
export function descreverSituacao(livro: LivroResposta): DescricaoDaSituacao {
  switch (livro.situacao) {
    case 'Pendente':
      return { rotulo: 'Na fila', tom: 'neutro', aviso: null, emAndamento: true };
    case 'Processando':
      return { rotulo: 'Lendo o PDF…', tom: 'neutro', aviso: null, emAndamento: true };
    case 'Falhou':
      return {
        rotulo: 'Falhou',
        tom: 'erro',
        aviso: livro.erro ?? 'O PDF não pôde ser lido.',
        emAndamento: false,
      };
    case 'Concluido':
      return { ...descreverConcluido(livro), emAndamento: false };
  }
}

function descreverConcluido(livro: LivroResposta): Omit<DescricaoDaSituacao, 'emAndamento'> {
  const total = livro.totalPaginas ?? 0;
  const semTexto = livro.paginasSemTexto ?? 0;
  const rotulo = `${total} ${total === 1 ? 'página' : 'páginas'}`;

  if (livro.pareceEscaneado) {
    return {
      rotulo,
      tom: 'atencao',
      aviso:
        `Parece escaneado: ${semTexto} de ${total} páginas não têm texto e ficam fora da consulta. ` +
        'A leitura de páginas em imagem (OCR) ainda não está disponível.',
    };
  }
  if (semTexto > 0) {
    return {
      rotulo,
      tom: 'neutro',
      aviso: `${semTexto} ${semTexto === 1 ? 'página sem texto fica' : 'páginas sem texto ficam'} fora da consulta.`,
    };
  }
  return { rotulo, tom: 'neutro', aviso: null };
}

/** "16,4 MB", "820 KB". */
export function formatarTamanho(bytes: number): string {
  const formato = new Intl.NumberFormat('pt-BR', { maximumFractionDigits: 1 });
  return bytes >= 1024 * 1024
    ? `${formato.format(bytes / (1024 * 1024))} MB`
    : `${formato.format(Math.max(1, Math.round(bytes / 1024)))} KB`;
}
