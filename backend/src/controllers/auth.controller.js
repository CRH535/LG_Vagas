import { getSupabaseAdmin, getSupabasePublic } from '../config/supabase.js';
import { getEnv } from '../config/env.js';
import { ApiError } from '../utils/api-error.js';
import { success } from '../utils/response.js';

function authError(error, fallback) {
  if (!error) {return;}
  const status = error.status === 429 ? 429 : 401;
  throw new ApiError(status, status === 429 ? 'LIMITE_DE_TENTATIVAS' : 'CREDENCIAIS_INVALIDAS', fallback);
}

export const authController = {
  async register(req,res){const {data,error}=await getSupabasePublic().auth.signUp({email:req.body.email,password:req.body.password,options:{data:{full_name:req.body.full_name}}});authError(error,'Não foi possível concluir o cadastro.');return success(res,{user:{id:data.user?.id,email:data.user?.email},session:data.session},'Cadastro realizado. Verifique seu e-mail quando solicitado.',201);},
  async login(req,res){const {data,error}=await getSupabasePublic().auth.signInWithPassword(req.body);authError(error,'E-mail ou senha inválidos.');return success(res,{user:{id:data.user.id,email:data.user.email},session:data.session},'Login realizado.');},
  async logout(req,res){const {error}=await getSupabaseAdmin().auth.admin.signOut(req.user.token,'global');if(error){throw new ApiError(502,'FALHA_NO_LOGOUT','Não foi possível encerrar a sessão.');}return res.status(204).send();},
  async forgot(req,res){await getSupabasePublic().auth.resetPasswordForEmail(req.body.email,{redirectTo:getEnv().PASSWORD_RESET_REDIRECT_URL});return success(res,null,'Se o e-mail estiver cadastrado, as instruções serão enviadas.');},
  async reset(req,res){const client=getSupabasePublic();const {error:sessionError}=await client.auth.setSession({access_token:req.body.access_token,refresh_token:req.body.refresh_token??req.body.access_token});if(sessionError){throw new ApiError(401,'TOKEN_INVALIDO','Token de recuperação inválido ou expirado.');}const {error}=await client.auth.updateUser({password:req.body.password});authError(error,'Não foi possível redefinir a senha.');return success(res,null,'Senha redefinida.');},
  async refresh(req,res){const {data,error}=await getSupabasePublic().auth.refreshSession({refresh_token:req.body.refresh_token});authError(error,'Refresh token inválido ou expirado.');return success(res,{session:data.session,user:data.user});},
  async me(req,res){return success(res,{id:req.user.id,email:req.user.email,full_name:req.user.full_name,role:req.user.role,account_status:req.user.account_status});}
};
