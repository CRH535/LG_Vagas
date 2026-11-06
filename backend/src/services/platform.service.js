import { PlatformRepository } from '../repositories/platform.repository.js';
import { conflict, forbidden, notFound, unprocessable } from '../utils/api-error.js';
import { createSignedUrl } from '../utils/storage.js';
import { getEnv } from '../config/env.js';

const applicationTransitions = {
  submitted: ['under_review', 'rejected', 'cancelled'], under_review: ['selected', 'interview', 'rejected', 'cancelled'],
  selected: ['interview', 'approved', 'rejected', 'cancelled'], interview: ['approved', 'rejected', 'cancelled'], approved: [], rejected: [], cancelled: []
};
const jobTransitions = {
  draft: ['published', 'cancelled'], published: ['paused', 'closed', 'cancelled'],
  paused: ['published', 'closed', 'cancelled'], closed: [], cancelled: []
};
const serviceTransitions = {
  draft: ['published', 'closed'], published: ['paused', 'closed'], paused: ['published', 'closed'], closed: []
};
const requestTransitions = {
  requested: ['accepted', 'rejected', 'cancelled'], accepted: ['in_progress', 'cancelled'], in_progress: ['completed', 'cancelled'],
  rejected: [], completed: [], cancelled: []
};
const accessRequestTransitions = {
  pendente: ['aprovada', 'rejeitada'], aprovada: ['revogada'], rejeitada: [], revogada: []
};

export class PlatformService {
  constructor(repository = new PlatformRepository()) { this.repository = repository; }
  health() { return this.repository.health(); }
  async profile(id, viewerId) { const p=await this.repository.profile(id); if(!p){throw notFound('Perfil');} if(p.profile_visibility==='restricted'&&viewerId!==id){throw forbidden('Este perfil é restrito.');}if(viewerId!==id){const publicProfile={...p};for(const field of ['phone','role','account_status','deleted_at']){delete publicProfile[field];}return publicProfile;}return p; }
  updateProfile(id,data){return this.repository.updateProfile(id,data);}
  async portfolio(id,viewerId){await this.profile(id,viewerId);return this.repository.portfolio(id);}
  createPortfolio(id,data){return this.repository.createPortfolio(id,data);}
  async updatePortfolio(userId,itemId,data){const r=await this.repository.updatePortfolio(userId,itemId,data);if(!r){throw notFound('Item do portfólio');}return r;}
  async deletePortfolio(userId,itemId){if(!await this.repository.deletePortfolio(userId,itemId)){throw notFound('Item do portfólio');}}
  reviews(id,q){return this.repository.reviews(id,q);}
  async requestAccess(userId,data){const r=await this.repository.createAccessRequest(userId,data);if(!r){throw conflict('Já existe uma solicitação pendente ou aprovada para esta permissão.');}return r;}
  myAccessRequests(id){return this.repository.myAccessRequests(id);}
  createCompany(id,data){return this.repository.createCompany(id,data);}
  async company(id){const r=await this.repository.company(id);if(!r){throw notFound('Empresa');}return r;}
  myCompanies(id){return this.repository.myCompanies(id);}
  async updateCompany(id,user,isAdmin,data){const r=await this.repository.updateCompany(id,user,isAdmin,data);if(!r){throw notFound('Empresa');}return r;}
  async deleteCompany(id,user,isAdmin){if(!await this.repository.deleteCompany(id,user,isAdmin)){throw notFound('Empresa');}}
  jobs(q){return this.repository.listJobs({...q,status:'published'});}
  adminJobs(q){return this.repository.listJobs({...q,status:q.status??'all'});}
  async job(id){const r=await this.repository.job(id);if(!r){throw notFound('Vaga');}return r;}
  async createJob(userId,data){const r=await this.repository.createJob(userId,data);if(!r){throw forbidden('A empresa informada não pertence ao usuário.');}return r;}
  async updateJob(id,user,isAdmin,data){const r=await this.repository.updateJob(id,user,isAdmin,data);if(!r){throw notFound('Vaga');}return r;}
  async setJobStatus(id,user,isAdmin,status){if(!Object.hasOwn(jobTransitions,status)){throw unprocessable('Status de vaga inválido.');}const current=await this.repository.manageableJob(id,user,isAdmin);if(!current){throw notFound('Vaga');}if(current.status!==status&&!jobTransitions[current.status]?.includes(status)){throw unprocessable(`Transição de ${current.status} para ${status} não permitida.`);}const r=await this.repository.setJobStatus(id,user,isAdmin,status);if(!r){throw notFound('Vaga');}return r;}
  async deleteJob(id,user,isAdmin){if(!await this.repository.deleteJob(id,user,isAdmin)){throw notFound('Vaga');}}
  myJobs(id){return this.repository.myJobs(id);}
  async saveJob(user,job){const r=await this.repository.saveJob(user,job);if(!r){throw conflict('Vaga inexistente ou já salva.');}return r;}
  async unsaveJob(user,job){if(!await this.repository.unsaveJob(user,job)){throw notFound('Favorito');}}
  savedJobs(user){return this.repository.savedJobs(user);}
  async apply(user,job,data){const r=await this.repository.applyToJob(user,job,data);if(r.reason==='closed'){throw unprocessable('A vaga não aceita mais candidaturas.');}if(r.reason==='self'){throw unprocessable('Não é possível candidatar-se à própria vaga.');}if(r.reason==='duplicate'){throw conflict('Você já se candidatou a esta vaga.');}return r.application;}
  myApplications(user,q){return this.repository.myApplications(user,q);}
  async application(id,user,isAdmin){const r=await this.repository.application(id,user,isAdmin);if(!r){throw notFound('Candidatura');}return r;}
  async jobApplications(job,user,isAdmin){const r=await this.repository.jobApplications(job,user,isAdmin);if(!r){throw forbidden('Somente o responsável pela vaga pode consultar candidaturas.');}return r;}
  async cancelApplication(id,user){const r=await this.repository.cancelApplication(id,user);if(!r){throw unprocessable('A candidatura não pode ser cancelada.');}return r;}
  async setApplicationStatus(id,user,isAdmin,status,note){if(!Object.hasOwn(applicationTransitions,status)){throw unprocessable('Status de candidatura inválido.');}const current=await this.repository.application(id,user,isAdmin);if(!current){throw notFound('Candidatura');}if(!applicationTransitions[current.status]?.includes(status)){throw unprocessable(`Transição de ${current.status} para ${status} não permitida.`);}const updated=await this.repository.setApplicationStatus(id,user,isAdmin,status,note);if(!updated){throw forbidden('Somente o responsável pela vaga pode alterar o processo seletivo.');}return updated;}
  async applicationHistory(id,user,isAdmin){const r=await this.repository.applicationHistory(id,user,isAdmin);if(!r){throw notFound('Candidatura');}return r;}
  async resumeUrl(id,user,isAdmin){const a=await this.application(id,user,isAdmin);return {url:await createSignedUrl('resumes',a.resume_path),expires_in:getEnv().SIGNED_URL_TTL_SECONDS};}
  services(q){return this.repository.listServices({...q,status:'published'});}
  adminServices(q){return this.repository.listServices({...q,status:q.status??'all'});}
  async service(id){const r=await this.repository.service(id);if(!r){throw notFound('Serviço');}return r;}
  createService(user,data){return this.repository.createService(user,data);}
  async updateService(id,user,isAdmin,data){const r=await this.repository.updateService(id,user,isAdmin,data);if(!r){throw notFound('Serviço');}return r;}
  async setServiceStatus(id,user,isAdmin,status){if(!Object.hasOwn(serviceTransitions,status)){throw unprocessable('Status de serviço inválido.');}const current=await this.repository.manageableService(id,user,isAdmin);if(!current){throw notFound('Serviço');}if(current.status!==status&&!serviceTransitions[current.status]?.includes(status)){throw unprocessable(`Transição de ${current.status} para ${status} não permitida.`);}const r=await this.repository.setServiceStatus(id,user,isAdmin,status);if(!r){throw notFound('Serviço');}return r;}
  async deleteService(id,user,isAdmin){if(!await this.repository.deleteService(id,user,isAdmin)){throw notFound('Serviço');}}
  myServices(user){return this.repository.myServices(user);}
  async addServiceMedia(service,user,data){const r=await this.repository.addServiceMedia(service,user,data);if(!r){throw notFound('Serviço');}return r;}
  async deleteServiceMedia(service,media,user){const r=await this.repository.deleteServiceMedia(service,media,user);if(!r){throw notFound('Mídia');}return r;}
  async createServiceRequest(service,user,data){const r=await this.repository.createServiceRequest(service,user,data);if(r.reason==='unavailable'){throw unprocessable('O serviço não está disponível.');}if(r.reason==='self'){throw unprocessable('Não é possível solicitar o próprio serviço.');}return r.request;}
  myServiceRequests(user){return this.repository.myServiceRequests(user);}
  async serviceRequest(id,user,isAdmin){const r=await this.repository.serviceRequest(id,user,isAdmin);if(!r){throw notFound('Solicitação');}return r;}
  async setServiceRequestStatus(id,user,isAdmin,status){if(!Object.hasOwn(requestTransitions,status)){throw unprocessable('Status inválido.');}const current=await this.serviceRequest(id,user,isAdmin);if(!requestTransitions[current.status]?.includes(status)){throw unprocessable(`Transição de ${current.status} para ${status} não permitida.`);}if(!isAdmin){const providerOnly=['accepted','rejected','in_progress','completed'];if(providerOnly.includes(status)&&user!==current.provider_id){throw forbidden('Somente o prestador pode realizar esta transição.');}if(status==='cancelled'&&user!==current.client_id&&user!==current.provider_id){throw forbidden();}}return this.repository.setServiceRequestStatus(id,user,isAdmin,status);}
  async createReview(request,user,data){const r=await this.repository.createReview(request,user,data);if(r.reason==='not_completed'){throw unprocessable('A avaliação exige um serviço concluído.');}if(r.reason==='duplicate'){throw conflict('Esta solicitação já foi avaliada.');}return r.review;}
  async updateReview(id,user,data){const r=await this.repository.updateReview(id,user,data);if(!r){throw notFound('Avaliação');}return r;}
  async deleteReview(id,user,isAdmin){if(!await this.repository.deleteReview(id,user,isAdmin)){throw notFound('Avaliação');}}
  async createConversation(user,participant,message){if(user===participant){throw unprocessable('Não é possível iniciar uma conversa consigo mesmo.');}const result=await this.repository.createConversation(user,participant,message);if(result.reason==='participant'){throw notFound('Participante');}return result;}
  conversations(user){return this.repository.conversations(user);}
  async messages(id,user,q){const r=await this.repository.messages(id,user,q);if(!r){throw forbidden();}return r;}
  async sendMessage(id,user,content){const r=await this.repository.sendMessage(id,user,content);if(!r){throw forbidden('Somente participantes podem enviar mensagens.');}return r;}
  async readConversation(id,user){const result=await this.repository.readConversation(id,user);if(result===undefined){throw forbidden('Somente participantes podem marcar a conversa como lida.');}return result;}
  notifications(user,q){return this.repository.notifications(user,q);}
  async readNotification(id,user){const r=await this.repository.readNotification(id,user);if(!r){throw notFound('Notificação');}return r;}
  readAllNotifications(user){return this.repository.readAllNotifications(user);}
  unreadCount(user){return this.repository.unreadCount(user);}
  preferences(user){return this.repository.preferences(user);}
  updatePreferences(user,data){return this.repository.updatePreferences(user,data);}
  dashboard(){return this.repository.adminDashboard();}
  adminUsers(q){return this.repository.adminUsers(q);}
  async adminUser(id){const r=await this.repository.profile(id);if(!r){throw notFound('Usuário');}return r;}
  async setUserStatus(id,admin,status){const r=await this.repository.setUserStatus(id,admin,status);if(!r){throw notFound('Usuário');}return r;}
  adminAccessRequests(q){return this.repository.adminAccessRequests(q);}
  async decideAccessRequest(id,admin,status,reason){if(!Object.hasOwn(accessRequestTransitions,status)){throw unprocessable('Status de permissão inválido.');}if(['rejeitada','revogada'].includes(status)&&!reason){throw unprocessable('O motivo é obrigatório para rejeitar ou revogar.');}const current=await this.repository.accessRequest(id);if(!current){throw notFound('Solicitação');}if(current.status!==status&&!accessRequestTransitions[current.status]?.includes(status)){throw unprocessable(`Transição de ${current.status} para ${status} não permitida.`);}const r=await this.repository.decideAccessRequest(id,admin,status,reason);if(!r){throw notFound('Solicitação');}return r;}
  auditLogs(q){return this.repository.auditLogs(q);}
  search(q){if(!q.q?.trim()){throw unprocessable('Informe o parâmetro q.');}return this.repository.globalSearch(q);}
}
