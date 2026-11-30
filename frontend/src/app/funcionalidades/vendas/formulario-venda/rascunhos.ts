import {
  ComandoCorrecaoPagamento,
  ComandoPagamento,
  formaAceita,
  PagamentoIndividualDemonstrativo,
} from '../../parcelas/pagamento.modelos';
import { selecionarParcelas } from '../../parcelas/pagamento.validacoes';
import { adicionarMeses, compararDatasCivis } from '../data-civil';
import { interpretarDinheiro } from '../dinheiro';
import { cpfValido, telefoneValido } from '../identificacao.validacoes';
import { ComandoCadastro, ComandoEdicaoCliente, Venda } from '../venda.modelos';
import { prepararCadastro } from '../venda.validacoes';
import { projetarVenda } from '../venda.calculos';
import {
  RecebimentoLeitura,
  VendaDetalheLeitura,
  VendaResumoLeitura,
} from '../../../nucleo/dados/modelos-leitura';

export interface RascunhoCliente {
  nome: string;
  cpf: string;
  telefone: string;
  descricao: string;
}

export interface RascunhoCadastro extends RascunhoCliente {
  dataVenda: string;
  valorTotal: string;
  temEntrada: '' | 'sim' | 'nao';
  valorEntrada: string;
  formaEntrada: string;
  quantidadeParcelas: string;
}

export interface RascunhoRecebimento {
  data: string;
  forma: string;
  valorRecebido: string;
  observacao: string;
}

export type ErrosCampos<T> = Partial<Record<keyof T, string>>;
export type Conversao<T, R> =
  | { readonly tipo: 'sucesso'; readonly comando: T }
  | { readonly tipo: 'invalido'; readonly erros: ErrosCampos<R>; readonly resumo: string | null };

export function iniciarCadastro(referencia: string): RascunhoCadastro {
  return {
    nome: '',
    cpf: '',
    telefone: '',
    descricao: '',
    dataVenda: referencia,
    valorTotal: '',
    temEntrada: '',
    valorEntrada: '',
    formaEntrada: '',
    quantidadeParcelas: '',
  };
}

export function copiarCliente(cliente: {
  readonly nome: string;
  readonly cpf: string | null;
  readonly telefone: string | null;
  readonly descricao?: string | null;
}): RascunhoCliente {
  return {
    nome: cliente.nome,
    cpf: cliente.cpf ?? '',
    telefone: cliente.telefone ?? '',
    descricao: cliente.descricao?.trim() || '',
  };
}

function copiarClienteParaComando(rascunho: RascunhoCliente): ComandoCadastro['cliente'] {
  return {
    nome: rascunho.nome,
    cpf: rascunho.cpf,
    telefone: rascunho.telefone,
    descricao: rascunho.descricao,
  };
}

function copiarClienteParaCadastro(rascunho: RascunhoCliente): ComandoCadastro['cliente'] {
  const cliente = copiarClienteParaComando(rascunho);
  const descricao = cliente.descricao?.trim();
  return {
    nome: cliente.nome,
    cpf: cliente.cpf,
    telefone: cliente.telefone,
    ...(descricao ? { descricao } : {}),
  };
}

export function errosCliente(rascunho: RascunhoCliente): ErrosCampos<RascunhoCliente> {
  const erros: ErrosCampos<RascunhoCliente> = {};
  if (!rascunho.nome.trim()) erros.nome = 'Informe o nome do cliente.';
  if (!cpfValido(rascunho.cpf)) erros.cpf = 'Informe CPF com 11 dígitos e verificadores válidos.';
  if (!telefoneValido(rascunho.telefone))
    erros.telefone = 'Informe telefone com DDD e 10 ou 11 dígitos, sem +55.';
  return erros;
}

export function errosEdicaoCliente(
  rascunho: RascunhoCliente,
  original: Pick<VendaResumoLeitura, 'proveniencia' | 'cliente' | 'revisao'> | null,
): ErrosCampos<RascunhoCliente> {
  const erros: ErrosCampos<RascunhoCliente> = {};
  if (!rascunho.nome.trim()) erros.nome = 'Informe o nome do cliente.';
  const cpfLegadoAusente =
    original?.proveniencia === 'Importada' &&
    original.revisao !== null &&
    original.cliente.cpf === null &&
    !rascunho.cpf.trim();
  const telefoneLegadoAusente =
    original?.proveniencia === 'Importada' &&
    original.revisao !== null &&
    original.cliente.telefone === null &&
    !rascunho.telefone.trim();
  if (!cpfLegadoAusente && !cpfValido(rascunho.cpf)) {
    erros.cpf = 'Informe CPF com 11 dígitos e verificadores válidos.';
  }
  if (!telefoneLegadoAusente && !telefoneValido(rascunho.telefone)) {
    erros.telefone = 'Informe telefone com DDD e 10 ou 11 dígitos, sem +55.';
  }
  return erros;
}

function dinheiro<T>(texto: string, campo: keyof T, erros: ErrosCampos<T>): number | null {
  try {
    const valor = interpretarDinheiro(texto);
    if (valor === 0) throw new RangeError('Informe um valor maior que zero.');
    return valor;
  } catch (erro) {
    erros[campo] = erro instanceof RangeError ? erro.message : 'Informe um valor válido em reais.';
    return null;
  }
}

export function inteiroPositivo(texto: string): number | null {
  const valor = Number(texto);
  return /^\d+$/.test(texto.trim()) && Number.isSafeInteger(valor) && valor > 0 ? valor : null;
}

export function iniciarRecebimento(referencia: string): RascunhoRecebimento {
  return { data: referencia, forma: '', valorRecebido: '', observacao: '' };
}

export function iniciarEdicaoRecebimento(
  pagamento: PagamentoIndividualDemonstrativo | RecebimentoLeitura,
): RascunhoRecebimento {
  return {
    data: pagamento.data ?? '',
    forma: pagamento.forma ?? '',
    valorRecebido: `${Math.floor(pagamento.valorCentavos / 100)},${String(
      pagamento.valorCentavos % 100,
    ).padStart(2, '0')}`,
    observacao: pagamento.observacao,
  };
}

function erroData(data: string, inicio: string | null, fim: string): string | null {
  try {
    if (compararDatasCivis(data, fim) > 0)
      return 'A data não pode ser futura à referência da sessão.';
    if (inicio && compararDatasCivis(data, inicio) < 0)
      return 'A data não pode ser anterior à venda.';
    return null;
  } catch {
    return 'Informe uma data existente entre os anos 0001 e 9999.';
  }
}

export function converterCadastro(
  rascunho: RascunhoCadastro,
  referencia: string,
): Conversao<ComandoCadastro, RascunhoCadastro> {
  const erros: ErrosCampos<RascunhoCadastro> = errosCliente(rascunho);
  const total = dinheiro(rascunho.valorTotal, 'valorTotal', erros);
  const data = erroData(rascunho.dataVenda, null, referencia);
  if (data) erros.dataVenda = data;
  const temEntrada =
    rascunho.temEntrada === 'sim' || rascunho.temEntrada === 'nao' ? rascunho.temEntrada : null;
  if (temEntrada === null) erros.temEntrada = 'Informe se a venda possui entrada ou não.';
  const quantidade = inteiroPositivo(rascunho.quantidadeParcelas);
  if (quantidade === null)
    erros.quantidadeParcelas = 'Informe quantidade inteira positiva e segura.';
  let entrada: ComandoCadastro['entrada'] = null;
  let valorEntrada = 0;
  if (temEntrada === 'sim') {
    const valor = dinheiro(rascunho.valorEntrada, 'valorEntrada', erros);
    if (valor !== null) {
      valorEntrada = valor;
      if (total !== null && valor >= total)
        erros.valorEntrada = 'A entrada deve ser menor que o total.';
      entrada = { valorCentavos: valor, data: rascunho.dataVenda, forma: rascunho.formaEntrada };
    }
    if (!formaAceita(rascunho.formaEntrada)) erros.formaEntrada = 'Selecione a forma da entrada.';
  }
  const quantidadeFutura = quantidade === null ? null : quantidade - (temEntrada === 'sim' ? 1 : 0);
  if (temEntrada === 'sim' && quantidade !== null && quantidade < 2)
    erros.quantidadeParcelas = 'Informe ao menos duas parcelas totais quando houver entrada.';
  if (
    quantidadeFutura !== null &&
    total !== null &&
    total > valorEntrada &&
    quantidadeFutura > total - valorEntrada
  )
    erros.quantidadeParcelas = 'Cada parcela deve valer ao menos R$ 0,01.';
  if (!data && quantidadeFutura !== null && quantidadeFutura > 0) {
    try {
      adicionarMeses(rascunho.dataVenda, quantidadeFutura);
    } catch {
      erros.quantidadeParcelas =
        'Os vencimentos ultrapassam o calendário até 9999. Revise data ou quantidade.';
    }
  }
  if (Object.keys(erros).length || total === null || quantidade === null)
    return { tipo: 'invalido', erros, resumo: null };
  return {
    tipo: 'sucesso',
    comando: {
      cliente: copiarClienteParaCadastro(rascunho),
      dataVenda: rascunho.dataVenda,
      valorTotalCentavos: total,
      quantidadeParcelas: quantidade,
      entrada,
    },
  };
}

/** ID exclusivamente local; não reserva nem consome identificador da fonte. */
export function prepararPrevia(rascunho: RascunhoCadastro, referencia: string) {
  const conversao = converterCadastro(rascunho, referencia);
  if (conversao.tipo !== 'sucesso') return null;
  const resultado = prepararCadastro(conversao.comando, referencia, 'previa/local');
  return resultado.tipo === 'sucesso' ? projetarVenda(resultado.valor, referencia) : null;
}

export function converterEdicao(
  rascunho: RascunhoCliente,
  vendaId: string,
  original: Pick<VendaResumoLeitura, 'proveniencia' | 'cliente' | 'revisao'> | null = null,
): Conversao<ComandoEdicaoCliente, RascunhoCliente> {
  const erros = errosEdicaoCliente(rascunho, original);
  if (Object.keys(erros).length) return { tipo: 'invalido', erros, resumo: null };
  const cpfLegadoAusente =
    original?.proveniencia === 'Importada' &&
    original.revisao !== null &&
    original.cliente.cpf === null &&
    !rascunho.cpf.trim();
  const telefoneLegadoAusente =
    original?.proveniencia === 'Importada' &&
    original.revisao !== null &&
    original.cliente.telefone === null &&
    !rascunho.telefone.trim();
  return {
    tipo: 'sucesso',
    comando: {
      vendaId,
      cliente: {
        nome: rascunho.nome,
        cpf: cpfLegadoAusente ? null : rascunho.cpf,
        telefone: telefoneLegadoAusente ? null : rascunho.telefone,
        descricao: rascunho.descricao,
      },
    },
  };
}

/** IDs são os capturados pelo formulário, jamais substituídos por novas pendências. */
export function converterRecebimento(
  rascunho: RascunhoRecebimento,
  venda: Venda,
  parcelaId: string,
  referencia: string,
): Conversao<ComandoPagamento, RascunhoRecebimento> {
  const erros: ErrosCampos<RascunhoRecebimento> = {};
  const data = erroData(rascunho.data, venda.dataVenda, referencia);
  if (data) erros.data = data;
  if (!formaAceita(rascunho.forma)) erros.forma = 'Selecione a forma do recebimento.';
  const valorRecebido = dinheiro(rascunho.valorRecebido, 'valorRecebido', erros);
  if (Array.from(rascunho.observacao).length > 20)
    erros.observacao = 'A observação deve ter no máximo 20 caracteres.';
  let resumo: string | null = null;
  let valorBase: number | null = null;
  try {
    const selecao = selecionarParcelas(venda, [parcelaId], referencia);
    if (selecao.tipo !== 'sucesso') resumo = selecao.mensagem;
    else valorBase = selecao.valor[0].valorCentavos;
  } catch {
    resumo = 'Não foi possível conferir a parcela. Feche e revise a venda.';
  }
  if (valorRecebido !== null && valorBase !== null && valorRecebido < valorBase)
    erros.valorRecebido = 'O valor recebido deve ser igual ou superior ao valor-base da parcela.';
  if (Object.keys(erros).length || resumo || valorRecebido === null)
    return { tipo: 'invalido', erros, resumo };
  return {
    tipo: 'sucesso',
    comando: {
      vendaId: venda.id,
      parcelaId,
      data: rascunho.data,
      forma: rascunho.forma,
      valorCentavos: valorRecebido,
      observacao: rascunho.observacao,
    },
  };
}

/** Converte baixa local usando somente parcela e revisão observadas no snapshot da API. */
export function converterRecebimentoLocal(
  rascunho: RascunhoRecebimento,
  detalhe: VendaDetalheLeitura,
  parcelaId: string,
  referencia: string,
): Conversao<ComandoPagamento, RascunhoRecebimento> {
  const erros: ErrosCampos<RascunhoRecebimento> = {};
  const data = erroData(rascunho.data, detalhe.resumo.dataVenda, referencia);
  if (data) erros.data = data;
  if (!formaAceita(rascunho.forma)) erros.forma = 'Selecione a forma do recebimento.';
  const valorRecebido = dinheiro(rascunho.valorRecebido, 'valorRecebido', erros);
  if (Array.from(rascunho.observacao).length > 20)
    erros.observacao = 'A observação deve ter no máximo 20 caracteres.';

  const parcela = detalhe.parcelas.find((item) => item.id === parcelaId);
  const primeiraPendente = detalhe.parcelas.find((item) => item.situacao !== 'Paga');
  let resumo: string | null = null;
  if (detalhe.resumo.statusAdministrativo !== 'Ativo') {
    resumo = 'Esta venda não está ativa para receber pagamentos.';
  } else if (!parcela) {
    resumo = 'A parcela selecionada não pertence à venda consultada.';
  } else if (parcela.situacao === 'Paga' || primeiraPendente?.id !== parcelaId) {
    resumo = 'Selecione somente a primeira parcela pendente, sem saltar parcelas.';
  }

  if (valorRecebido !== null && parcela && valorRecebido < parcela.valorBaseCentavos) {
    erros.valorRecebido = 'O valor recebido deve ser igual ou superior ao valor-base da parcela.';
  }
  if (Object.keys(erros).length || resumo || valorRecebido === null || !parcela) {
    return { tipo: 'invalido', erros, resumo };
  }
  return {
    tipo: 'sucesso',
    comando: {
      vendaId: detalhe.resumo.id,
      parcelaId,
      data: rascunho.data,
      forma: rascunho.forma,
      valorCentavos: valorRecebido,
      observacao: rascunho.observacao,
    },
  };
}

export function converterEdicaoRecebimento(
  rascunho: RascunhoRecebimento,
  venda: Venda,
  recebimentoId: string,
  referencia: string,
): Conversao<ComandoCorrecaoPagamento, RascunhoRecebimento> {
  const erros: ErrosCampos<RascunhoRecebimento> = {};
  const data = erroData(rascunho.data, venda.dataVenda, referencia);
  if (data) erros.data = data;
  if (!formaAceita(rascunho.forma)) erros.forma = 'Selecione uma forma aceita.';
  const valorRecebido = dinheiro(rascunho.valorRecebido, 'valorRecebido', erros);
  if (Array.from(rascunho.observacao).length > 20)
    erros.observacao = 'A observação deve ter no máximo 20 caracteres.';

  let resumo: string | null = null;
  let pagamento: PagamentoIndividualDemonstrativo | null = null;
  let valorBase: number | null = null;
  try {
    const atual = venda.recebimentos.find((item) => item.id === recebimentoId);
    if (
      venda.statusAdministrativo !== 'Ativo' ||
      !atual ||
      atual.origem !== 'individual' ||
      atual.alocacoes.length !== 1
    ) {
      resumo = 'Este recebimento não está disponível para correção nesta venda.';
    } else {
      const parcela = venda.parcelas.find((item) => item.id === atual.alocacoes[0].parcelaId);
      if (!parcela) resumo = 'Não foi possível localizar a parcela deste recebimento.';
      else {
        pagamento = atual;
        valorBase = parcela.valorCentavos;
      }
    }
  } catch {
    resumo = 'Não foi possível conferir o recebimento. Feche e revise a venda.';
  }

  if (valorRecebido !== null && valorBase !== null && valorRecebido < valorBase)
    erros.valorRecebido = 'O valor corrigido deve ser igual ou superior ao valor-base da parcela.';
  if (Object.keys(erros).length || resumo || valorRecebido === null || !pagamento)
    return { tipo: 'invalido', erros, resumo };
  return {
    tipo: 'sucesso',
    comando: {
      vendaId: venda.id,
      recebimentoId: pagamento.id,
      valorCentavos: valorRecebido,
      data: rascunho.data,
      forma: rascunho.forma,
      observacao: rascunho.observacao,
    },
  };
}

/** Converte correção local a partir do snapshot HTTP, sem reconstruir a venda de domínio. */
export function converterEdicaoRecebimentoLocal(
  rascunho: RascunhoRecebimento,
  detalhe: VendaDetalheLeitura,
  recebimentoId: string,
  referencia: string,
): Conversao<ComandoCorrecaoPagamento, RascunhoRecebimento> {
  const erros: ErrosCampos<RascunhoRecebimento> = {};
  const data = erroData(rascunho.data, detalhe.resumo.dataVenda, referencia);
  if (data) erros.data = data;
  if (!formaAceita(rascunho.forma)) erros.forma = 'Selecione uma forma aceita.';
  const valorRecebido = dinheiro(rascunho.valorRecebido, 'valorRecebido', erros);
  if (Array.from(rascunho.observacao).length > 20)
    erros.observacao = 'A observação deve ter no máximo 20 caracteres.';

  let resumo: string | null = null;
  const recebimento = detalhe.recebimentos.find((item) => item.id === recebimentoId);
  let parcelaId: string | null = null;
  let valorBase: number | null = null;
  if (detalhe.resumo.statusAdministrativo !== 'Ativo') {
    resumo = 'Somente recebimentos de vendas ativas podem ser corrigidos.';
  } else if (!recebimento || recebimento.origem !== 'Individual') {
    resumo = 'Este recebimento não está disponível para correção nesta venda.';
  } else if (recebimento.alocacoes.length !== 1) {
    resumo = 'Somente recebimentos individuais vinculados a uma parcela podem ser corrigidos.';
  } else {
    const alocacao = recebimento.alocacoes[0];
    const parcela = alocacao
      ? detalhe.parcelas.find((item) => item.id === alocacao.parcelaId)
      : undefined;
    if (!alocacao || !parcela) {
      resumo = 'Não foi possível localizar a parcela deste recebimento.';
    } else {
      parcelaId = parcela.id;
      valorBase = parcela.valorBaseCentavos;
    }
  }

  if (valorRecebido !== null && valorBase !== null && valorRecebido < valorBase)
    erros.valorRecebido = 'O valor corrigido deve ser igual ou superior ao valor-base da parcela.';
  if (Object.keys(erros).length || resumo || valorRecebido === null || parcelaId === null)
    return { tipo: 'invalido', erros, resumo };

  return {
    tipo: 'sucesso',
    comando: {
      vendaId: detalhe.resumo.id,
      recebimentoId,
      valorCentavos: valorRecebido,
      data: rascunho.data,
      forma: rascunho.forma,
      observacao: rascunho.observacao,
    },
  };
}
