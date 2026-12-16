"use client";

import { useRouter } from "next/navigation";
import { useState } from "react";
import { useForm, useWatch } from "react-hook-form";
import { zodResolver } from "@hookform/resolvers/zod";
import { z } from "zod";
import { ErroApi } from "@/lib/api/cliente";
import { useSessao } from "@/lib/api/sessao";
import { gerarSlug } from "@/lib/formatos";
import { aplicarErrosDaApi } from "@/lib/formularios";
import { email, nome, senha } from "@/lib/validacoes";
import { useHidratado } from "@/lib/hidratado";
import { Botao } from "@/components/ui/botao";
import { CampoTexto, ErroFormulario } from "@/components/ui/campos";

const esquema = z.object({
  nomeEmpresa: nome(120),
  slug: z.string().trim().max(60).regex(/^$|^[a-z0-9]+(-[a-z0-9]+)*$/, "Use letras minúsculas, números e hífens."),
  nome: nome(120),
  email,
  senha,
});
type Dados = z.infer<typeof esquema>;
const CAMPOS = ["nomeEmpresa", "slug", "nome", "email", "senha"] as const;

export function FormularioCadastro() {
  const hidratado = useHidratado();
  const { cadastrar } = useSessao();
  const router = useRouter();
  const [erroGeral, setErroGeral] = useState<string | null>(null);
  const [slugEditado, setSlugEditado] = useState(false);
  const { register, control, handleSubmit, setError, setValue, formState: { errors, isSubmitting } } = useForm<Dados>({
    resolver: zodResolver(esquema),
    defaultValues: { nomeEmpresa: "", slug: "", nome: "", email: "", senha: "" },
  });

  const slug = useWatch({ control, name: "slug" });
  const campoNomeEmpresa = register("nomeEmpresa");
  const campoSlug = register("slug");

  const enviar = handleSubmit(async (dados) => {
    setErroGeral(null);
    try {
      await cadastrar({ ...dados, slug: dados.slug || null });
      router.replace("/painel");
    } catch (erro) {
      // Endereço em uso: a API sugere um livre; já deixamos no campo.
      if (erro instanceof ErroApi && erro.status === 409 && typeof erro.extras.sugestao === "string") {
        setValue("slug", erro.extras.sugestao);
        setSlugEditado(true);
        setError("slug", { type: "servidor", message: `${erro.detalhe} Sugerimos este endereço livre.` }, { shouldFocus: true });
        return;
      }
      setErroGeral(aplicarErrosDaApi(erro, setError, CAMPOS));
    }
  });

  return (
    <form onSubmit={enviar} method="post" noValidate className="space-y-4">
      <ErroFormulario mensagem={erroGeral} />
      <CampoTexto
        rotulo="Nome da empresa"
        autoFocus
        placeholder="Ex.: Barbearia do Zé"
        erro={errors.nomeEmpresa?.message}
        {...campoNomeEmpresa}
        onChange={(e) => {
          void campoNomeEmpresa.onChange(e);
          if (!slugEditado) setValue("slug", gerarSlug(e.target.value));
        }}
      />
      <CampoTexto
        rotulo="Endereço da sua página"
        erro={errors.slug?.message}
        dica={<>Seus clientes vão agendar em <span className="font-medium text-stone-700">/empresa/{slug || "sua-empresa"}</span></>}
        {...campoSlug}
        onChange={(e) => {
          setSlugEditado(true);
          void campoSlug.onChange(e);
        }}
      />
      <CampoTexto rotulo="Seu nome" autoComplete="name" erro={errors.nome?.message} {...register("nome")} />
      <CampoTexto rotulo="E-mail" type="email" autoComplete="email" erro={errors.email?.message} {...register("email")} />
      <CampoTexto rotulo="Senha" type="password" autoComplete="new-password" dica="Pelo menos 8 caracteres." erro={errors.senha?.message} {...register("senha")} />
      <Botao type="submit" carregando={isSubmitting} disabled={!hidratado} className="w-full">Criar conta</Botao>
    </form>
  );
}
