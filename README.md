# SmartOrders

API de gerenciamento de pedidos com um agente de IA que responde perguntas em linguagem natural. O agente consulta pedidos, busca regras em documentos internos (RAG) e obtém estimativas de entrega de um servidor externo (MCP).

É um projeto de estudo em .NET 10, baseado no livro *AI Agents com .NET: da IA que responde à IA que executa*. A ideia que orienta o código é:

> A IA interpreta a intenção. A aplicação continua no controle.

## Sumário

- [Arquitetura](#arquitetura)
- [Tecnologias](#tecnologias)
- [Pré-requisitos](#pré-requisitos)
- [Passo a passo para subir](#passo-a-passo-para-subir)
- [Exemplos de uso](#exemplos-de-uso)
- [Configuração](#configuração)
- [Testes](#testes)
- [Problemas comuns](#problemas-comuns)
- [Limitações conhecidas](#limitações-conhecidas)

## Arquitetura

```mermaid
flowchart TD
    U[Usuário] --> API[SmartOrders.Api]
    API -->|endpoints REST| APP[Application]
    API -->|endpoints de chat| AG[Agente de IA]
    AG <--> LLM[Modelo: Ollama, OpenAI ou Anthropic]
    AG --> T[Ferramentas de pedidos]
    AG --> R[Busca de políticas - RAG]
    AG --> M[Cliente MCP]
    T --> APP
    APP --> D[Domain]
    T --> DB[(Repositório em memória)]
    APP --> DB
    R --> K[Documentos .md + embeddings]
    M -->|protocolo MCP| S[SmartOrders.ShippingMcp]
```

O modelo não acessa os dados diretamente. Ele pede uma ferramenta, a aplicação a executa e devolve o resultado para ele montar a resposta.

### Projetos

| Projeto | Responsabilidade | Depende de |
|---|---|---|
| `src/SmartOrders.Domain` | Entidade `Order` e regras de negócio | Nenhum |
| `src/SmartOrders.Application` | Casos de uso e interfaces | Domain |
| `src/SmartOrders.Infrastructure` | Agentes, ferramentas, RAG, cliente MCP e repositório | Application |
| `src/SmartOrders.Api` | Endpoints HTTP e Swagger | Application, Infrastructure |
| `src/SmartOrders.ShippingMcp` | Servidor MCP de entregas. Simula um sistema externo | Nenhum |
| `tests/SmartOrders.UnitTests` | Testes | Application, Infrastructure, ShippingMcp |

### O agente

Há três agentes, um por provedor. Todos compartilham instruções, ferramentas e histórico, definidos em [OrderAgentCapabilities.cs](src/SmartOrders.Infrastructure/AI/OrderAgentCapabilities.cs).

| Ferramenta | O que faz | Origem |
|---|---|---|
| `obter_pedidos_atrasados` | Lista os pedidos com prazo vencido | Local |
| `obter_pedido_informacao` | Detalha um pedido pelo id | Local |
| `buscar_pedido_por_nome` | Encontra um pedido pelo nome | Local |
| `buscar_politicas` | Busca regras nos documentos internos | Local (RAG) |
| `calculate_delivery_estimate` | Estima a entrega para um CEP | Servidor MCP |

Todas são **somente de leitura**: o agente não altera pedidos.

- **RAG:** as políticas em [Knowledge/](src/SmartOrders.Infrastructure/Knowledge) são divididas por seção e transformadas em embeddings. A busca devolve os trechos mais parecidos com a pergunta.
- **MCP:** se o servidor de entregas estiver fora do ar, o agente continua respondendo sobre pedidos e políticas.
- **Histórico:** fica em memória, com as 6 últimas interações, e expira após 30 minutos sem uso.

## Tecnologias

| Tecnologia | Versão | Uso |
|---|---|---|
| .NET / ASP.NET Core | 10 | Plataforma e API (minimal APIs) |
| Microsoft Agent Framework | 1.29.0 | Agentes e execução de ferramentas |
| Model Context Protocol (SDK C#) | 2.5.0 | Servidor e cliente MCP |
| Ollama | testado com 0.16.3 | Modelos locais: `llama3.1` (chat) e `nomic-embed-text` (embeddings) |
| OpenAI e Anthropic | opcional | Provedores alternativos de chat |
| OpenAPI + Swagger UI | 10.0.12 / 11.0.1 | Documentação e teste dos endpoints |
| xUnit | 2.9.3 | Testes |

## Pré-requisitos

| Item | Necessário para |
|---|---|
| [SDK do .NET 10](https://dotnet.microsoft.com/download) | Tudo |
| [Ollama](https://ollama.com/download) | Chat local e busca de políticas, **esta em qualquer provedor** |
| Cerca de 5,2 GB de disco | Os dois modelos do Ollama |
| [Node.js](https://nodejs.org) (opcional) | MCP Inspector, uma tela para testar o servidor MCP |
| Chave de API da OpenAI ou Anthropic (opcional) | Só para os agentes desses provedores |

## Passo a passo para subir

Execute os comandos na raiz do projeto.

**1. Baixe os modelos do Ollama**

```bash
ollama pull llama3.1
ollama pull nomic-embed-text
```

O Ollama precisa estar em execução. Se não estiver, rode `ollama serve` em outro terminal.

**2. Configure a API**

```bash
dotnet user-secrets set "OLLAMA_ENDPOINT" "http://localhost:11434/v1" --project src/SmartOrders.Api
dotnet user-secrets set "OLLAMA_MODEL" "llama3.1" --project src/SmartOrders.Api
```

Os valores ficam no seu usuário, fora da pasta do projeto. Para usar OpenAI ou Anthropic, veja [Configuração](#configuração).

**3. Suba as aplicações**

No Linux ou WSL:

```bash
./smartorders.sh start
```

No Windows, no macOS ou se o `.sh` não funcionar:

```bash
dotnet run smartorders.cs start
```

Os dois fazem o mesmo. O `smartorders.cs` mantém o terminal ocupado enquanto as aplicações rodam, e a primeira execução pode levar alguns minutos.

O script compila e inicia o servidor MCP, a API e, se houver Node.js, o MCP Inspector.

| Serviço | Endereço |
|---|---|
| API (Swagger) | http://localhost:5229/swagger/index.html |
| Servidor MCP | http://localhost:3001 |
| MCP Inspector | Mostrado pelo script, já com o token de acesso |

**4. Teste**

```bash
curl http://localhost:5229/orders/delayed
```

Devem aparecer os pedidos B e A.

**5. Encerre quando terminar**

Use o mesmo script que iniciou as aplicações:

```bash
./smartorders.sh stop
```

Com o `smartorders.cs`, basta `Ctrl+C`. Também é possível encerrar de outro terminal:

```bash
dotnet run smartorders.cs stop
```

### Subida manual

Use dois terminais, com o servidor MCP primeiro:

```bash
dotnet run --project src/SmartOrders.ShippingMcp
```

```bash
dotnet run --project src/SmartOrders.Api
```

## Exemplos de uso

Todos podem ser feitos pelo Swagger. Os dados iniciais são três pedidos, com datas relativas ao momento em que a API sobe:

| Pedido | Valor | Situação | Final do id |
|---|---|---|---|
| Pedido A | R$ 1.200 | Atrasado há 2 dias | `...00000a` |
| Pedido B | R$ 8.900 | Atrasado há 5 dias | `...00000b` |
| Pedido C | R$ 450 | No prazo | `...00000c` |

### Conversar com o agente

| Endpoint | Provedor |
|---|---|
| `POST /agentOllama/chat` | Ollama |
| `POST /agentOpenApi/chat` | OpenAI |
| `POST /agentAnthropic/chat` | Anthropic |

```bash
curl -X POST http://localhost:5229/agentOllama/chat \
  -H "Content-Type: application/json" \
  -d '{"message": "Qual a política de cancelamento para pedido em Processing?"}'
```

```json
{
  "response": "De acordo com as políticas internas, um pedido em processing (em processamento) pode ser cancelado após aprovação de um supervisor. Refere-se ao documento \"PoliticaCancelamento.md\", [...]",
  "conversationId": "1a93415bfebb469b972ba286de831f5d"
}
```

A redação muda a cada execução. Outras perguntas para testar:

| Pergunta | O que demonstra |
|---|---|
| Quais pedidos estão atrasados? | Ferramenta de pedidos |
| Me fale mais sobre o Pedido A | Busca pelo nome |
| Qual o prazo para devolução? | RAG |
| Qual a previsão de entrega expressa para o CEP 01001-000? | Servidor MCP |

### Continuar uma conversa

No navegador (Swagger), a conversa continua sozinha, por um cookie de sessão. No `curl`, guarde e reenvie o cookie:

```bash
curl -b cookies.txt -c cookies.txt -X POST http://localhost:5229/agentOllama/chat \
  -H "Content-Type: application/json" \
  -d '{"message": "Quais pedidos estão atrasados?"}'

curl -b cookies.txt -c cookies.txt -X POST http://localhost:5229/agentOllama/chat \
  -H "Content-Type: application/json" \
  -d '{"message": "Me fale mais sobre o Pedido A"}'
```

Outra opção é enviar no corpo o `conversationId` recebido na resposta anterior.

### Endpoints sem IA

| Endpoint | O que faz |
|---|---|
| `GET /orders/delayed` | Lista os pedidos atrasados, do maior valor para o menor |
| `POST /orders/{id}/review` | Coloca um pedido em revisão |
| `GET /policies` | Mostra as políticas e o arquivo de origem de cada uma |

```bash
curl -i -X POST http://localhost:5229/orders/00000000-0000-0000-0000-00000000000b/review \
  -H "Content-Type: application/json" \
  -d '{"reason": "Prazo de entrega vencido"}'
```

A resposta é `204 No Content`, e o pedido passa a aparecer com o status `UnderReview` em `/orders/delayed`.

## Configuração

Defina com `dotnet user-secrets set "CHAVE" "valor" --project src/SmartOrders.Api` ou com variáveis de ambiente. **Nunca coloque chaves de API em arquivos do projeto.**

| Chave | Obrigatória | Descrição |
|---|---|---|
| `OLLAMA_ENDPOINT` | Sim | Endereço do Ollama, terminado em `/v1` |
| `OLLAMA_MODEL` | Agente Ollama | Modelo de chat. Precisa suportar ferramentas |
| `OLLAMA_EMBEDDING_MODEL` | Não | Modelo de embeddings. Padrão: `nomic-embed-text` |
| `OPEN_API_KEY` | Agente OpenAI | Chave da OpenAI. Atenção: o nome é `OPEN_API_KEY`, não `OPENAI_API_KEY` |
| `AI_MODEL` | Agente OpenAI | Modelo da OpenAI |
| `ANTHROPIC_API_KEY` | Agente Anthropic | Chave da Anthropic |
| `ANTHROPIC_MODEL` | Agente Anthropic | Modelo da Anthropic. Exemplo: `claude-opus-5-6` |
| `SHIPPING_MCP_URL` | Não | Endereço do servidor MCP. Padrão: `http://localhost:3001` |

As chaves da OpenAI e da Anthropic são de contas de API, cobradas por uso e separadas das assinaturas do ChatGPT e do Claude. Com esses provedores, a pergunta e os dados consultados são enviados para fora da sua máquina.

Ao trocar o modelo de embeddings ou as políticas, revise a nota mínima da busca (`MinimumScore`) em [KnowledgeServiceCollectionExtensions.cs](src/SmartOrders.Infrastructure/Knowledge/KnowledgeServiceCollectionExtensions.cs).

## Testes

```bash
dotnet test tests/SmartOrders.UnitTests
```

Não precisam do Ollama nem do servidor MCP. Os testes com o modelo real aparecem como ignorados e só rodam quando solicitados:

```bash
RUN_OLLAMA_TESTS=1 dotnet test tests/SmartOrders.UnitTests --filter Category=Ollama
```

Eles podem falhar de vez em quando, porque dependem das decisões do modelo. O cenário "Me conte uma piada" é o mais instável com o `llama3.1`.

## Problemas comuns

| Sintoma | Causa e solução |
|---|---|
| `OLLAMA_ENDPOINT not configured` ou outra chave `not configured` | Falta configurar a chave. Veja o passo 2 e a seção [Configuração](#configuração) |
| Aviso de Ollama não encontrado na porta 11434 | Inicie o Ollama com `ollama serve` |
| Erro de modelo não encontrado | Baixe o modelo com `ollama pull` |
| `A porta ... já está em uso` | Rode o `stop` do script que iniciou as aplicações ou encerre o programa que usa a porta |
| O agente não estima entregas | Confira se o servidor MCP está rodando na porta 3001 |
| Uma aplicação não inicia | Veja os logs em `.run/` |

## Limitações conhecidas

Por ser um projeto de estudo, ele **não está pronto para produção**:

- Não há autenticação na API nem no servidor MCP, e as conversas não são vinculadas a um usuário.
- Pedidos e conversas ficam em memória e são perdidos ao reiniciar a API.
- As ferramentas de ação (solicitar revisão pelo agente) existem no código, mas não foram entregues ao agente. Cancelamento e aprovação humana não foram implementados.
- A API não trata erros de negócio: um pedido inexistente, por exemplo, resulta em erro 500.
- O `llama3.1` nem sempre combina duas ferramentas na mesma pergunta e às vezes acrescenta detalhes incorretos.
- Os agentes OpenAI e Anthropic foram testados só com servidores simulados, não com os modelos reais.
- A estimativa de entrega é fictícia: 2 dias para expressa e 5 para padrão.
