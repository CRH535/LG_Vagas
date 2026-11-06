import { beforeAll, describe, expect, it } from 'vitest';
import request from 'supertest';
import { ApiError } from '../src/utils/api-error.js';
import { documentedRouteCount, loadOpenApi } from '../src/docs/openapi.js';

const USER='11111111-1111-4111-8111-111111111111';
const ID='22222222-2222-4222-8222-222222222222';
const env={NODE_ENV:'test',LOG_LEVEL:'silent',allowedOrigins:['http://localhost:5173']};
let createApp;

beforeAll(async()=>{({createApp}=await import('../src/app.js'));});

function appWith(overrides={}){
  const service=new Proxy(overrides,{get(target,key){if(key in target){return target[key];}return async()=>({});}});
  const authenticate=(req,_res,next)=>{const token=req.get('authorization');if(!token){return next(new ApiError(401,'NAO_AUTENTICADO','Token Bearer ausente.'));}req.user={id:USER,role:token.includes('admin')?'administrador':'usuario',account_status:'active'};next();};
  const requireAdmin=(req,_res,next)=>req.user.role==='administrador'?next():next(new ApiError(403,'ACESSO_NEGADO','Exclusivo para administradores.'));
  const requirePermission=(permission)=>(req,_res,next)=>req.get('x-permission')===permission?next():next(new ApiError(403,'ACESSO_NEGADO','Permissão necessária.'));
  const upload=()=>((req,_res,next)=>{req.body ??={};req.file={buffer:Buffer.from('test'),mimetype:'application/pdf',originalname:'cv.pdf'};next();});
  return createApp({service,env,routerDependencies:{authenticate,requireAdmin,requirePermission,uploadResume:upload,uploadImage:upload,uploadFile:async()=>({path:`${USER}/resume.pdf`,url:'https://example.test/file'})}});
}

describe('LG Vagas API',()=>{
  it('health check conectado',async()=>{const r=await request(appWith({health:async()=>true})).get('/api/health');expect(r.status).toBe(200);expect(r.body.data.database).toBe('connected');});
  it('cadastro rejeita dados inválidos',async()=>{const r=await request(appWith()).post('/api/auth/register').send({email:'x',password:'1'});expect(r.status).toBe(400);expect(r.body.error.code).toBe('DADOS_INVALIDOS');});
  it('login inválido é rejeitado antes do provedor',async()=>{const r=await request(appWith()).post('/api/auth/login').send({email:'invalido',password:''});expect(r.status).toBe(400);});
  it('rota protegida exige token',async()=>{const r=await request(appWith()).get('/api/profiles/me');expect(r.status).toBe(401);});
  it('rota administrativa bloqueia usuário comum',async()=>{const r=await request(appWith()).get('/api/admin/dashboard').set('Authorization','Bearer user');expect(r.status).toBe(403);});
  it('atualiza perfil autenticado',async()=>{const r=await request(appWith({updateProfile:async(id,data)=>({id,...data})})).patch('/api/profiles/me').set('Authorization','Bearer user').send({full_name:'Nome Atualizado'});expect(r.status).toBe(200);expect(r.body.data.full_name).toBe('Nome Atualizado');});
  it('cria solicitação de permissão',async()=>{const r=await request(appWith({requestAccess:async(_id,data)=>({id:ID,...data})})).post('/api/access-requests').set('Authorization','Bearer user').send({permission:'publicar_vaga',justification:'Justificativa válida para publicar.'});expect(r.status).toBe(201);});
  it('nega publicação de vaga sem permissão',async()=>{const r=await request(appWith()).post('/api/jobs').set('Authorization','Bearer user').send({});expect(r.status).toBe(403);});
  it('publica vaga quando autorizado',async()=>{const body={company_id:ID,title:'Desenvolvedor Backend',description:'Descrição suficientemente completa da vaga.',category:'Tecnologia',employment_type:'CLT',work_model:'remoto'};const r=await request(appWith({createJob:async(_id,data)=>({id:ID,...data})})).post('/api/jobs').set('Authorization','Bearer user').set('x-permission','publicar_vaga').send(body);expect(r.status).toBe(201);expect(r.body.data.id).toBe(ID);});
  it('nega mudança de status de vaga quando a permissão foi revogada',async()=>{const r=await request(appWith()).patch(`/api/jobs/${ID}/status`).set('Authorization','Bearer user').send({status:'paused'});expect(r.status).toBe(403);});
  it('retorna 409 em candidatura duplicada',async()=>{const r=await request(appWith({apply:async()=>{throw new ApiError(409,'CONFLITO','Você já se candidatou.');}})).post(`/api/jobs/${ID}/applications`).set('Authorization','Bearer user').field('cover_message','Olá');expect(r.status).toBe(409);});
  it('altera status de candidatura',async()=>{const r=await request(appWith({setApplicationStatus:async(_id,_u,_a,status)=>({id:ID,status})})).patch(`/api/applications/${ID}/status`).set('Authorization','Bearer user').send({status:'under_review'});expect(r.status).toBe(200);expect(r.body.data.status).toBe('under_review');});
  it('nega serviço sem permissão',async()=>{const r=await request(appWith()).post('/api/services').set('Authorization','Bearer user').send({});expect(r.status).toBe(403);});
  it('nega mudança de status de serviço quando a permissão foi revogada',async()=>{const r=await request(appWith()).patch(`/api/services/${ID}/status`).set('Authorization','Bearer user').send({status:'paused'});expect(r.status).toBe(403);});
  it('cria solicitação de serviço',async()=>{const r=await request(appWith({createServiceRequest:async()=>({id:ID,status:'requested'})})).post(`/api/services/${ID}/requests`).set('Authorization','Bearer user').send({need_description:'Preciso de um trabalho detalhado.'});expect(r.status).toBe(201);});
  it('rejeita avaliação sem serviço concluído',async()=>{const r=await request(appWith({createReview:async()=>{throw new ApiError(422,'REGRA_DE_NEGOCIO','Serviço não concluído.');}})).post(`/api/service-requests/${ID}/review`).set('Authorization','Bearer user').send({rating:5});expect(r.status).toBe(422);});
  it('nega acesso indevido à conversa',async()=>{const r=await request(appWith({messages:async()=>{throw new ApiError(403,'ACESSO_NEGADO','Somente participantes.');}})).get(`/api/conversations/${ID}/messages`).set('Authorization','Bearer user');expect(r.status).toBe(403);});
  it('nega acesso indevido ao currículo',async()=>{const r=await request(appWith({resumeUrl:async()=>{throw new ApiError(404,'RECURSO_NAO_ENCONTRADO','Candidatura não encontrada.');}})).get(`/api/applications/${ID}/resume-url`).set('Authorization','Bearer user');expect(r.status).toBe(404);});
  it('normaliza paginação e filtros',async()=>{let query;const r=await request(appWith({jobs:async(q)=>{query=q;return [];}})).get('/api/jobs?page=2&limit=10&state=sp&q=node');expect(r.status).toBe(200);expect(query).toMatchObject({page:2,limit:10,state:'SP',q:'node'});});
  it('usa listagem administrativa dedicada para consultar rascunhos',async()=>{let query;const r=await request(appWith({adminJobs:async(q)=>{query=q;return [];}})).get('/api/admin/jobs?status=draft').set('Authorization','Bearer admin');expect(r.status).toBe(200);expect(query.status).toBe('draft');});
  it('padroniza recurso inexistente',async()=>{const r=await request(appWith({job:async()=>{throw new ApiError(404,'RECURSO_NAO_ENCONTRADO','Vaga não encontrada.');}})).get(`/api/jobs/${ID}`);expect(r.status).toBe(404);expect(r.body).toMatchObject({success:false,error:{code:'RECURSO_NAO_ENCONTRADO'}});});
  it('documenta todas as rotas no OpenAPI',()=>{const document=loadOpenApi();const operations=Object.values(document.paths).reduce((sum,pathItem)=>sum+Object.keys(pathItem).filter((key)=>['get','post','patch','delete'].includes(key)).length,0);expect(operations).toBe(documentedRouteCount);});
});
