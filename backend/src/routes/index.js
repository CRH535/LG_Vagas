import { Router } from 'express';
import rateLimit from 'express-rate-limit';
import { authController } from '../controllers/auth.controller.js';
import { createPlatformController } from '../controllers/platform.controller.js';
import { authenticate } from '../middlewares/auth.middleware.js';
import { requireAdmin } from '../middlewares/admin.middleware.js';
import { requirePermission } from '../middlewares/permissions.middleware.js';
import { validate } from '../middlewares/validation.middleware.js';
import { uploadImage, uploadResume } from '../middlewares/upload.middleware.js';
import { asyncHandler } from '../utils/async-handler.js';
import * as s from '../validators/schemas.js';

const wrap = (handler) => asyncHandler(handler);
const v = (schemas) => validate(schemas);

export function createApiRouter(service, dependencies = {}) {
  const router = Router();
  const c = createPlatformController(service, { upload: dependencies.uploadFile, remove: dependencies.deleteFile });
  const auth = dependencies.authenticate ?? authenticate;
  const admin = dependencies.requireAdmin ?? requireAdmin;
  const permission = dependencies.requirePermission ?? requirePermission;
  const imageUpload = dependencies.uploadImage ?? uploadImage;
  const resumeUpload = dependencies.uploadResume ?? uploadResume;
  const authLimit = rateLimit({ windowMs: 15 * 60 * 1000, limit: 10, standardHeaders: 'draft-8', legacyHeaders: false, message: { success:false,error:{code:'LIMITE_DE_TENTATIVAS',message:'Muitas tentativas. Tente novamente mais tarde.',details:[]} } });

  router.get('/health', wrap(c.health));
  router.post('/auth/register', authLimit, v({body:s.registerBody}), wrap(authController.register));
  router.post('/auth/login', authLimit, v({body:s.loginBody}), wrap(authController.login));
  router.post('/auth/forgot-password', authLimit, v({body:s.emailBody}), wrap(authController.forgot));
  router.post('/auth/reset-password', authLimit, v({body:s.resetBody}), wrap(authController.reset));
  router.post('/auth/refresh', authLimit, v({body:s.refreshBody}), wrap(authController.refresh));
  router.post('/auth/logout', auth, wrap(authController.logout));
  router.get('/auth/me', auth, wrap(authController.me));

  router.get('/profiles/me', auth, wrap(c.myProfile));
  router.patch('/profiles/me', auth, v({body:s.profileBody}), wrap(c.updateProfile));
  router.post('/profiles/me/avatar', auth, imageUpload(), wrap(c.avatar));
  router.post('/profiles/me/cover', auth, imageUpload(), wrap(c.cover));
  router.post('/profiles/me/portfolio', auth, v({body:s.portfolioBody}), wrap(c.createPortfolio));
  router.patch('/profiles/me/portfolio/:itemId', auth, v({params:s.itemIdParams,body:s.portfolioBody.partial()}), wrap(c.updatePortfolio));
  router.delete('/profiles/me/portfolio/:itemId', auth, v({params:s.itemIdParams}), wrap(c.deletePortfolio));
  router.get('/profiles/:id/portfolio', v({params:s.idParams}), wrap(c.portfolio));
  router.get('/profiles/:id/reviews', v({params:s.idParams,query:s.pagination}), wrap(c.reviews));
  router.get('/profiles/:id', v({params:s.idParams}), wrap(c.profile));
  router.post('/access-requests', auth, v({body:s.accessRequestBody}), wrap(c.requestAccess));
  router.get('/access-requests/me', auth, wrap(c.myAccessRequests));

  router.post('/companies', auth, v({body:s.companyBody}), wrap(c.createCompany));
  router.get('/companies/me', auth, wrap(c.myCompanies));
  router.get('/companies/:id', v({params:s.idParams}), wrap(c.company));
  router.patch('/companies/:id', auth, v({params:s.idParams,body:s.companyBody.partial()}), wrap(c.updateCompany));
  router.delete('/companies/:id', auth, v({params:s.idParams}), wrap(c.deleteCompany));

  router.get('/jobs/saved/me', auth, wrap(c.savedJobs));
  router.get('/jobs/mine', auth, wrap(c.myJobs));
  router.get('/jobs', v({query:s.pagination}), wrap(c.jobs));
  router.get('/jobs/:id', v({params:s.idParams}), wrap(c.job));
  router.post('/jobs', auth, permission('publicar_vaga'), v({body:s.jobBody}), wrap(c.createJob));
  router.patch('/jobs/:id', auth, v({params:s.idParams,body:s.jobPatchBody}), wrap(c.updateJob));
  router.delete('/jobs/:id', auth, v({params:s.idParams}), wrap(c.deleteJob));
  router.patch('/jobs/:id/status', auth, permission('publicar_vaga'), v({params:s.idParams,body:s.statusBody}), wrap(c.jobStatus));
  router.post('/jobs/:id/save', auth, v({params:s.idParams}), wrap(c.saveJob));
  router.delete('/jobs/:id/save', auth, v({params:s.idParams}), wrap(c.unsaveJob));
  router.post('/jobs/:jobId/applications', auth, resumeUpload(), v({params:s.jobIdParams,body:s.applicationBody}), wrap(c.apply));
  router.get('/jobs/:jobId/applications', auth, v({params:s.jobIdParams}), wrap(c.jobApplications));

  router.get('/applications/me', auth, v({query:s.pagination}), wrap(c.myApplications));
  router.get('/applications/:id', auth, v({params:s.idParams}), wrap(c.application));
  router.patch('/applications/:id/cancel', auth, v({params:s.idParams}), wrap(c.cancelApplication));
  router.patch('/applications/:id/status', auth, v({params:s.idParams,body:s.statusBody}), wrap(c.applicationStatus));
  router.get('/applications/:id/history', auth, v({params:s.idParams}), wrap(c.applicationHistory));
  router.get('/applications/:id/resume-url', auth, v({params:s.idParams}), wrap(c.resumeUrl));

  router.get('/services/mine', auth, wrap(c.myServices));
  router.get('/services', v({query:s.pagination}), wrap(c.services));
  router.get('/services/:id', v({params:s.idParams}), wrap(c.service));
  router.post('/services', auth, permission('publicar_servico'), v({body:s.serviceBody}), wrap(c.createService));
  router.patch('/services/:id', auth, v({params:s.idParams,body:s.servicePatchBody}), wrap(c.updateService));
  router.delete('/services/:id', auth, v({params:s.idParams}), wrap(c.deleteService));
  router.patch('/services/:id/status', auth, permission('publicar_servico'), v({params:s.idParams,body:s.statusBody}), wrap(c.serviceStatus));
  router.post('/services/:id/media', auth, imageUpload(), v({params:s.idParams}), wrap(c.addServiceMedia));
  router.delete('/services/:id/media/:mediaId', auth, v({params:s.mediaParams}), wrap(c.deleteServiceMedia));
  router.post('/services/:serviceId/requests', auth, v({params:s.serviceIdParams,body:s.serviceRequestBody}), wrap(c.createServiceRequest));

  router.get('/service-requests/me', auth, wrap(c.myServiceRequests));
  router.get('/service-requests/:id', auth, v({params:s.idParams}), wrap(c.serviceRequest));
  router.patch('/service-requests/:id/status', auth, v({params:s.idParams,body:s.statusBody}), wrap(c.serviceRequestStatus));
  router.post('/service-requests/:requestId/review', auth, v({params:s.requestIdParams,body:s.reviewBody}), wrap(c.createReview));
  router.patch('/reviews/:id', auth, v({params:s.idParams,body:s.reviewBody.partial()}), wrap(c.updateReview));
  router.delete('/reviews/:id', auth, v({params:s.idParams}), wrap(c.deleteReview));

  router.post('/conversations', auth, v({body:s.conversationBody}), wrap(c.createConversation));
  router.get('/conversations', auth, wrap(c.conversations));
  router.get('/conversations/:id/messages', auth, v({params:s.idParams,query:s.pagination}), wrap(c.messages));
  router.post('/conversations/:id/messages', auth, v({params:s.idParams,body:s.messageBody}), wrap(c.sendMessage));
  router.patch('/conversations/:id/read', auth, v({params:s.idParams}), wrap(c.readConversation));
  router.get('/notifications/unread-count', auth, wrap(c.unreadCount));
  router.get('/notifications', auth, v({query:s.pagination}), wrap(c.notifications));
  router.patch('/notifications/read-all', auth, wrap(c.readAllNotifications));
  router.patch('/notifications/:id/read', auth, v({params:s.idParams}), wrap(c.readNotification));
  router.get('/preferences', auth, wrap(c.preferences));
  router.patch('/preferences', auth, v({body:s.preferencesBody}), wrap(c.updatePreferences));
  router.patch('/preferences/notifications', auth, v({body:s.preferencesBody.pick({notification_settings:true})}), wrap(c.updatePreferences));
  router.patch('/preferences/privacy', auth, v({body:s.preferencesBody.pick({privacy_settings:true})}), wrap(c.updatePreferences));
  router.get('/search', v({query:s.searchQuery}), wrap(c.search));

  router.use('/admin', auth, admin);
  router.get('/admin/dashboard', wrap(c.dashboard));
  router.get('/admin/users', v({query:s.pagination}), wrap(c.adminUsers));
  router.get('/admin/users/:id', v({params:s.idParams}), wrap(c.adminUser));
  router.patch('/admin/users/:id/block', v({params:s.idParams}), wrap(c.blockUser));
  router.patch('/admin/users/:id/unblock', v({params:s.idParams}), wrap(c.unblockUser));
  router.get('/admin/access-requests', v({query:s.pagination}), wrap(c.adminAccessRequests));
  router.patch('/admin/access-requests/:id/approve', v({params:s.idParams,body:s.decisionBody}), wrap(c.approveAccess));
  router.patch('/admin/access-requests/:id/reject', v({params:s.idParams,body:s.decisionBody}), wrap(c.rejectAccess));
  router.patch('/admin/access-requests/:id/revoke', v({params:s.idParams,body:s.decisionBody}), wrap(c.revokeAccess));
  router.get('/admin/jobs', v({query:s.pagination}), wrap(c.adminJobs));
  router.patch('/admin/jobs/:id/moderate', v({params:s.idParams,body:s.statusBody}), wrap(c.moderateJob));
  router.get('/admin/services', v({query:s.pagination}), wrap(c.adminServices));
  router.patch('/admin/services/:id/moderate', v({params:s.idParams,body:s.statusBody}), wrap(c.moderateService));
  router.get('/admin/audit-logs', v({query:s.pagination}), wrap(c.auditLogs));
  return router;
}
