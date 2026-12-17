"use client";

import { useForm } from "react-hook-form";
import { zodResolver } from "@hookform/resolvers/zod";
import { z } from "zod";
import { useState } from "react";
import { useTrocarSenha } from "@/lib/api/recursos";
import { useUsuario } from "@/lib/api/sessao";
import { aplicarErrosDaApi } from "@/lib/formularios";
import { senha } from "@/lib/validacoes";
import { useAvisos } from "@/components/ui/avisos";
import { Botao } from "@/components/ui/botao";
import { CampoTexto, ErroFormulario } from "@/components/ui/campos";
import { CabecalhoPagina, Cartao } from "@/components/ui/estados";

const esquema = z
  .object({ senhaAtual: z.string().min(1, "Informe a senha atual."), novaSenha: senha, confirmacao: z.string() })
  .refine((d) => d.novaSenha === d.confirmacao, { path: ["confirmacao"], message: "As senhas não conferem." })
  .refine((d) => d.novaSenha !== d.senhaAtual, { path: ["novaSenha"], message: "A senha nova precisa ser diferente da atual." });
type Dados = z.infer<typeof esquema>;

export function TelaMinhaConta() {
  const usuario = useUsuario();
  const trocar = useTrocarSenha();
  const avisar = useAvisos();
  const [erroGeral, setErroGeral] = useState<string | null>(null);
  const { register, handleSubmit, setError, reset, formState: { errors, isSubmitting } } = useForm<Dados>({
    resolver: zodResolver(esquema),
    defaultValues: { senhaAtual: "", novaSenha: "", confirmacao: "" },
  });

  const enviar = handleSubmit(async ({ senhaAtual, novaSenha }) => {
    setErroGeral(null);
    try {
      await trocar.mutateAsync({ senhaAtual, novaSenha });
      reset();
      avisar("Senha alterada. As sessões em outros aparelhos foram encerradas.");
    } catch (erro) {
      setErroGeral(aplicarErrosDaApi(erro, setError, ["senhaAtual", "novaSenha"]));
    }
  });

  return (
    <>
      <CabecalhoPagina titulo="Minha conta" />
      <div className="grid gap-6 lg:grid-cols-2">
        <Cartao className="p-4 sm:p-6">
          <h2 className="font-semibold text-stone-900">Seus dados</h2>
          <dl className="mt-4 space-y-3 text-sm">
            <div><dt className="text-stone-500">Nome</dt><dd className="text-stone-900">{usuario.nome}</dd></div>
            <div><dt className="text-stone-500">E-mail (para entrar)</dt><dd className="text-stone-900">{usuario.email}</dd></div>
            <div><dt className="text-stone-500">Papel</dt><dd className="text-stone-900">{usuario.papel === "Dono" ? "Dono" : "Recepção"} em {usuario.empresa.nome}</dd></div>
          </dl>
        </Cartao>
        <Cartao className="p-4 sm:p-6">
          <h2 className="font-semibold text-stone-900">Trocar senha</h2>
          <p className="mt-1 text-sm text-stone-600">Depois de trocar, quem estiver logado com a sua conta em outro aparelho sai.</p>
          <form onSubmit={enviar} method="post" noValidate className="mt-4 space-y-4">
            <ErroFormulario mensagem={erroGeral} />
            <CampoTexto rotulo="Senha atual" type="password" autoComplete="current-password" erro={errors.senhaAtual?.message} {...register("senhaAtual")} />
            <CampoTexto rotulo="Nova senha" type="password" autoComplete="new-password" dica="Pelo menos 8 caracteres." erro={errors.novaSenha?.message} {...register("novaSenha")} />
            <CampoTexto rotulo="Repita a nova senha" type="password" autoComplete="new-password" erro={errors.confirmacao?.message} {...register("confirmacao")} />
            <div className="flex justify-end">
              <Botao type="submit" carregando={isSubmitting}>Trocar senha</Botao>
            </div>
          </form>
        </Cartao>
      </div>
    </>
  );
}
