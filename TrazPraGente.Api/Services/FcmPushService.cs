using FirebaseAdmin;
using FirebaseAdmin.Messaging;
using Microsoft.EntityFrameworkCore;
using TrazPraGente.Api.Data;
using TrazPraGente.Api.Entities;

namespace TrazPraGente.Api.Services;

public interface IFcmPushService
{
    Task NotificarNovoPedidoAsync(Pedido pedido, IReadOnlyCollection<Guid> destinatariosIds, CancellationToken cancellationToken = default);
    Task NotificarNoMercadoAsync(Pedido pedido, Usuario comprador, IReadOnlyCollection<Guid> destinatariosIds, CancellationToken cancellationToken = default);
    Task NotificarPedidoConcluidoAsync(Pedido pedido, Usuario finalizador, IReadOnlyCollection<Guid> destinatariosIds, CancellationToken cancellationToken = default);
    Task NotificarCompraParcialAsync(Pedido pedido, Usuario comprador, int itensPendentes, IReadOnlyCollection<Guid> destinatariosIds, CancellationToken cancellationToken = default);
    Task NotificarItemAtualizadoAsync(Pedido pedido, PedidoItem item, Usuario autor, IReadOnlyCollection<Guid> destinatariosIds, CancellationToken cancellationToken = default);
    Task NotificarNovoItemAdicionadoAsync(Pedido pedido, PedidoItem item, Usuario criador, IReadOnlyCollection<Guid> destinatariosIds, CancellationToken cancellationToken = default);
    Task NotificarItemRemovidoAsync(Pedido pedido, string descricaoItem, Usuario criador, IReadOnlyCollection<Guid> destinatariosIds, CancellationToken cancellationToken = default);
    Task NotificarPedidoRecusadoAsync(Pedido pedido, Usuario destinatario, IReadOnlyCollection<Guid> destinatariosIds, CancellationToken cancellationToken = default);
    Task NotificarPedidoCanceladoAsync(Pedido pedido, Usuario criador, IReadOnlyCollection<Guid> destinatariosIds, CancellationToken cancellationToken = default);
    Task NotificarCompraAbandonadaAsync(Pedido pedido, Usuario comprador, IReadOnlyCollection<Guid> destinatariosIds, CancellationToken cancellationToken = default);
    Task NotificarNovaSolicitacaoConexaoAsync(Usuario solicitante, Guid destinatarioId, CancellationToken cancellationToken = default);
    Task<(bool Enviado, string Mensagem)> EnviarPushTesteAsync(Usuario usuario, CancellationToken cancellationToken = default);
}

/// <summary>
/// Serviço gratuito de envio de notificações Push via Firebase Cloud Messaging (FCM) usando FirebaseAdmin.Messaging.
/// Opera com degradação graciosa quando o Firebase Admin SDK não está configurado localmente.
/// </summary>
public sealed class FcmPushService(
    AppDbContext dbContext,
    ILogger<FcmPushService> logger) : IFcmPushService
{
    public async Task NotificarNovoPedidoAsync(
        Pedido pedido,
        IReadOnlyCollection<Guid> destinatariosIds,
        CancellationToken cancellationToken = default)
    {
        var destinoTexto = !string.IsNullOrWhiteSpace(pedido.Grupo?.Nome)
            ? $" em {pedido.Grupo.Nome}"
            : string.Empty;

        var titulo = $"Novo Traz pra Gente{destinoTexto}!";
        var resumoItens = string.Join(", ", pedido.Itens.Take(3).Select(i => i.Descricao));
        if (pedido.Itens.Count > 3)
        {
            resumoItens += $" (+{pedido.Itens.Count - 3})";
        }

        var corpo = $"{pedido.Solicitante.Nome} pediu ({pedido.Itens.Count}): {resumoItens}";
        var dados = new Dictionary<string, string>
        {
            ["tipo"] = "novo_pedido",
            ["pedidoId"] = pedido.Id.ToString()
        };

        await EnviarParaUsuariosAsync(destinatariosIds, titulo, corpo, dados, cancellationToken);
    }

    public async Task NotificarNoMercadoAsync(
        Pedido pedido,
        Usuario comprador,
        IReadOnlyCollection<Guid> destinatariosIds,
        CancellationToken cancellationToken = default)
    {
        var contexto = !string.IsNullOrWhiteSpace(pedido.Grupo?.Nome)
            ? pedido.Grupo.Nome
            : (!string.IsNullOrWhiteSpace(pedido.Titulo) ? $"\"{pedido.Titulo}\"" : "seu pedido");

        var titulo = "No mercado agora!";
        var corpo = $"{comprador.Nome} está comprando em {contexto}.";
        var dados = new Dictionary<string, string>
        {
            ["tipo"] = "no_mercado",
            ["pedidoId"] = pedido.Id.ToString()
        };

        await EnviarParaUsuariosAsync(destinatariosIds, titulo, corpo, dados, cancellationToken);
    }

    public async Task NotificarPedidoConcluidoAsync(
        Pedido pedido,
        Usuario finalizador,
        IReadOnlyCollection<Guid> destinatariosIds,
        CancellationToken cancellationToken = default)
    {
        var comprados = pedido.Itens.Count(i => i.Comprado);
        var emFalta = pedido.Itens.Count(i => i.EmFalta);
        var pendentes = pedido.Itens.Count(i => !i.Comprado && !i.EmFalta);
        var detalheFalta = emFalta > 0 ? $" ({emFalta} em falta)" : string.Empty;

        string titulo;
        string corpo;
        if (!pedido.GrupoId.HasValue && pendentes > 0)
        {
            var unidade = pendentes == 1 ? "item pendente" : "itens pendentes";
            titulo = "Compra finalizada (incompleta)";
            corpo = $"{finalizador.Nome} finalizou o pedido de forma incompleta: {comprados}/{pedido.Itens.Count} comprados{detalheFalta} ({pendentes} {unidade}).";
        }
        else
        {
            titulo = "Compra finalizada!";
            corpo = $"{finalizador.Nome} concluiu o pedido: {comprados}/{pedido.Itens.Count} itens comprados{detalheFalta}.";
        }
        var dados = new Dictionary<string, string>
        {
            ["tipo"] = "pedido_concluido",
            ["pedidoId"] = pedido.Id.ToString()
        };

        await EnviarParaUsuariosAsync(destinatariosIds, titulo, corpo, dados, cancellationToken);
    }

    public async Task NotificarCompraParcialAsync(
        Pedido pedido,
        Usuario comprador,
        int itensPendentes,
        IReadOnlyCollection<Guid> destinatariosIds,
        CancellationToken cancellationToken = default)
    {
        var contexto = !string.IsNullOrWhiteSpace(pedido.Grupo?.Nome)
            ? pedido.Grupo.Nome
            : (!string.IsNullOrWhiteSpace(pedido.Titulo) ? pedido.Titulo : "a lista");

        var comprados = pedido.Itens.Count(i => i.Comprado);
        var unidade = itensPendentes == 1 ? "item pendente" : "itens pendentes";

        var titulo = "Compra parcial concluída";
        var corpo = $"{comprador.Nome} concluiu sua parte em {contexto} ({comprados}/{pedido.Itens.Count} comprados • {itensPendentes} {unidade}).";
        var dados = new Dictionary<string, string>
        {
            ["tipo"] = "compra_parcial",
            ["pedidoId"] = pedido.Id.ToString()
        };

        await EnviarParaUsuariosAsync(destinatariosIds, titulo, corpo, dados, cancellationToken);
    }

    public async Task NotificarItemAtualizadoAsync(
        Pedido pedido,
        PedidoItem item,
        Usuario autor,
        IReadOnlyCollection<Guid> destinatariosIds,
        CancellationToken cancellationToken = default)
    {
        if (!item.Comprado && !item.EmFalta)
        {
            return;
        }

        var contexto = !string.IsNullOrWhiteSpace(pedido.Grupo?.Nome)
            ? pedido.Grupo.Nome
            : (!string.IsNullOrWhiteSpace(pedido.Titulo) ? pedido.Titulo : "Lista de Compras");

        var comprados = pedido.Itens.Count(i => i.Comprado);
        var titulo = $"Atualização • {contexto}";
        var corpo = item.Comprado
            ? $"{autor.Nome} comprou \"{item.Descricao}\" ({comprados}/{pedido.Itens.Count})."
            : $"{autor.Nome} marcou \"{item.Descricao}\" como não tinha.";

        var dados = new Dictionary<string, string>
        {
            ["tipo"] = item.Comprado ? "item_comprado" : "item_em_falta",
            ["pedidoId"] = pedido.Id.ToString(),
            ["itemId"] = item.Id.ToString()
        };

        await EnviarParaUsuariosAsync(
            destinatariosIds,
            titulo,
            corpo,
            dados,
            cancellationToken,
            androidTag: $"pedido-itens-{pedido.Id:N}");
    }

    public async Task NotificarNovoItemAdicionadoAsync(
        Pedido pedido,
        PedidoItem item,
        Usuario criador,
        IReadOnlyCollection<Guid> destinatariosIds,
        CancellationToken cancellationToken = default)
    {
        var contexto = !string.IsNullOrWhiteSpace(pedido.Grupo?.Nome)
            ? pedido.Grupo.Nome
            : (!string.IsNullOrWhiteSpace(pedido.Titulo) ? pedido.Titulo : "Lista de Compras");

        var qtd = string.IsNullOrWhiteSpace(item.Quantidade) ? string.Empty : $" ({item.Quantidade})";
        var titulo = $"Novo item • {contexto}";
        var corpo = $"{criador.Nome} adicionou \"{item.Descricao}\"{qtd} à lista.";
        var dados = new Dictionary<string, string>
        {
            ["tipo"] = "item_adicionado",
            ["pedidoId"] = pedido.Id.ToString(),
            ["itemId"] = item.Id.ToString()
        };

        await EnviarParaUsuariosAsync(destinatariosIds, titulo, corpo, dados, cancellationToken);
    }

    public async Task NotificarItemRemovidoAsync(
        Pedido pedido,
        string descricaoItem,
        Usuario criador,
        IReadOnlyCollection<Guid> destinatariosIds,
        CancellationToken cancellationToken = default)
    {
        var contexto = !string.IsNullOrWhiteSpace(pedido.Grupo?.Nome)
            ? pedido.Grupo.Nome
            : (!string.IsNullOrWhiteSpace(pedido.Titulo) ? pedido.Titulo : "Lista de Compras");

        var titulo = $"Item removido • {contexto}";
        var corpo = $"{criador.Nome} removeu \"{descricaoItem}\" da lista.";
        var dados = new Dictionary<string, string>
        {
            ["tipo"] = "item_removido",
            ["pedidoId"] = pedido.Id.ToString()
        };

        await EnviarParaUsuariosAsync(destinatariosIds, titulo, corpo, dados, cancellationToken);
    }

    public async Task NotificarPedidoRecusadoAsync(
        Pedido pedido,
        Usuario destinatario,
        IReadOnlyCollection<Guid> destinatariosIds,
        CancellationToken cancellationToken = default)
    {
        var titulo = "Pedido recusado";
        var corpo = string.IsNullOrWhiteSpace(pedido.MotivoRecusa)
            ? $"{destinatario.Nome} não pode ir buscar o pedido agora."
            : $"{destinatario.Nome} não pode ir: \"{pedido.MotivoRecusa}\"";

        var dados = new Dictionary<string, string>
        {
            ["tipo"] = "pedido_recusado",
            ["pedidoId"] = pedido.Id.ToString()
        };

        await EnviarParaUsuariosAsync(destinatariosIds, titulo, corpo, dados, cancellationToken);
    }

    public async Task NotificarPedidoCanceladoAsync(
        Pedido pedido,
        Usuario criador,
        IReadOnlyCollection<Guid> destinatariosIds,
        CancellationToken cancellationToken = default)
    {
        var contexto = !string.IsNullOrWhiteSpace(pedido.Grupo?.Nome)
            ? pedido.Grupo.Nome
            : (!string.IsNullOrWhiteSpace(pedido.Titulo) ? $"\"{pedido.Titulo}\"" : "o pedido");

        var titulo = "Pedido cancelado";
        var corpo = $"{criador.Nome} cancelou o pedido em {contexto}.";
        var dados = new Dictionary<string, string>
        {
            ["tipo"] = "pedido_cancelado",
            ["pedidoId"] = pedido.Id.ToString()
        };

        await EnviarParaUsuariosAsync(destinatariosIds, titulo, corpo, dados, cancellationToken);
    }

    public async Task NotificarCompraAbandonadaAsync(
        Pedido pedido,
        Usuario comprador,
        IReadOnlyCollection<Guid> destinatariosIds,
        CancellationToken cancellationToken = default)
    {
        var contexto = !string.IsNullOrWhiteSpace(pedido.Grupo?.Nome)
            ? pedido.Grupo.Nome
            : (!string.IsNullOrWhiteSpace(pedido.Titulo) ? $"\"{pedido.Titulo}\"" : "o pedido");

        var titulo = "Compra abandonada";
        var corpo = $"{comprador.Nome} saiu da compra em {contexto}. O pedido continua aberto.";
        var dados = new Dictionary<string, string>
        {
            ["tipo"] = "compra_abandonada",
            ["pedidoId"] = pedido.Id.ToString()
        };

        await EnviarParaUsuariosAsync(destinatariosIds, titulo, corpo, dados, cancellationToken);
    }

    public async Task NotificarNovaSolicitacaoConexaoAsync(
        Usuario solicitante,
        Guid destinatarioId,
        CancellationToken cancellationToken = default)
    {
        var titulo = "Novo pedido de conexão";
        var corpo = $"{solicitante.Nome} quer se conectar com você no Traz pra Gente.";
        var dados = new Dictionary<string, string>
        {
            ["tipo"] = "solicitacao_conexao",
            ["solicitanteId"] = solicitante.Id.ToString()
        };

        await EnviarParaUsuariosAsync([destinatarioId], titulo, corpo, dados, cancellationToken);
    }

    public async Task<(bool Enviado, string Mensagem)> EnviarPushTesteAsync(
        Usuario usuario,
        CancellationToken cancellationToken = default)
    {
        if (FirebaseApp.DefaultInstance is null)
        {
            return (false, "FirebaseAdmin não está configurado no servidor.");
        }

        if (string.IsNullOrWhiteSpace(usuario.FcmToken))
        {
            return (false, "Seu usuário ainda não possui FcmToken registrado. Abra o app no celular e aceite a permissão de notificações.");
        }

        try
        {
#pragma warning disable CS0618 // Plugin.Firebase.CloudMessaging retorna Registration Token (142 chars); Message.Token aceita tanto registration token quanto FID.
            var message = new Message
            {
                Token = usuario.FcmToken,
#pragma warning restore CS0618
                Notification = new Notification
                {
                    Title = "Traz pra Gente — Teste de Push",
                    Body = $"Olá, {usuario.Nome}! As notificações push estão funcionando corretamente."
                },
                Data = new Dictionary<string, string>
                {
                    ["tipo"] = "teste_push"
                },
                Android = new AndroidConfig
                {
                    Priority = Priority.High,
                    Notification = new AndroidNotification
                    {
                        ChannelId = "trazpragente_default",
                        Sound = "default"
                    }
                },
                Apns = new ApnsConfig
                {
                    Aps = new Aps
                    {
                        Sound = "default"
                    }
                }
            };

            var messageId = await FirebaseMessaging.DefaultInstance.SendAsync(message, cancellationToken);
            return (true, $"Push enviado com sucesso pelo FCM (messageId: {messageId}).");
        }
        catch (FirebaseMessagingException ex)
        {
            logger.LogWarning(ex, "Erro FCM ao enviar push de teste para usuário {UsuarioId}.", usuario.Id);
            return (false, $"Erro FCM ({ex.MessagingErrorCode}): {ex.Message}");
        }
    }

    private async Task EnviarParaUsuariosAsync(
        IReadOnlyCollection<Guid> usuariosIds,
        string titulo,
        string corpo,
        IReadOnlyDictionary<string, string> dados,
        CancellationToken cancellationToken,
        string? androidTag = null)
    {
        if (usuariosIds.Count == 0)
        {
            return;
        }

        if (FirebaseApp.DefaultInstance is null)
        {
            logger.LogDebug(
                "FirebaseApp não configurado. Push '{Titulo}' para {Quantidade} usuário(s) ignorado em modo local.",
                titulo,
                usuariosIds.Count);
            return;
        }

        var tokens = await dbContext.Usuarios
            .AsNoTracking()
            .Where(u => usuariosIds.Contains(u.Id) && !string.IsNullOrWhiteSpace(u.FcmToken))
            .Select(u => u.FcmToken!)
            .Distinct()
            .ToListAsync(cancellationToken);

        if (tokens.Count == 0)
        {
            return;
        }

        try
        {
            var messaging = FirebaseMessaging.DefaultInstance;

#pragma warning disable CS0618 // Plugin.Firebase.CloudMessaging retorna Registration Token (142 chars); MulticastMessage.Tokens aceita tanto registration token quanto FID.
            var multicast = new MulticastMessage
            {
                Tokens = tokens,
#pragma warning restore CS0618
                Notification = new Notification
                {
                    Title = titulo,
                    Body = corpo
                },
                Data = dados,
                Android = new AndroidConfig
                {
                    Priority = Priority.High,
                    Notification = new AndroidNotification
                    {
                        ChannelId = "trazpragente_default",
                        Sound = "default",
                        Tag = androidTag
                    }
                },
                Apns = new ApnsConfig
                {
                    Aps = new Aps
                    {
                        Sound = "default"
                    }
                }
            };

            var resposta = await messaging.SendEachForMulticastAsync(multicast, cancellationToken);

            if (resposta.FailureCount > 0)
            {
                await LimparTokensInvalidosAsync(tokens, resposta, cancellationToken);
            }
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Falha ao enviar push notification FCM '{Titulo}'.", titulo);
        }
    }

    private async Task LimparTokensInvalidosAsync(
        IReadOnlyList<string> tokens,
        BatchResponse resposta,
        CancellationToken cancellationToken)
    {
        var tokensInvalidos = new List<string>();

        for (var i = 0; i < resposta.Responses.Count; i++)
        {
            var item = resposta.Responses[i];
            if (!item.IsSuccess && item.Exception is FirebaseMessagingException fcmEx)
            {
                if (fcmEx.MessagingErrorCode is MessagingErrorCode.Unregistered or MessagingErrorCode.InvalidArgument)
                {
                    tokensInvalidos.Add(tokens[i]);
                }
                else
                {
                    logger.LogWarning(
                        "Erro FCM ({ErrorCode}) ao enviar push para token índice {Indice}.",
                        fcmEx.MessagingErrorCode,
                        i);
                }
            }
        }

        if (tokensInvalidos.Count == 0)
        {
            return;
        }

        var usuariosComTokenInvalido = await dbContext.Usuarios
            .Where(u => u.FcmToken != null && tokensInvalidos.Contains(u.FcmToken))
            .ToListAsync(cancellationToken);

        foreach (var usuario in usuariosComTokenInvalido)
        {
            usuario.FcmToken = null;
        }

        await dbContext.SaveChangesAsync(cancellationToken);
        logger.LogInformation("Removidos {Count} token(s) FCM inválidos/expirados.", usuariosComTokenInvalido.Count);
    }
}
