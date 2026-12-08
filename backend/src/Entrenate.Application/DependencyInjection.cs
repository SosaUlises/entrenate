using Entrenate.Application.Coach.AdaptiveTraining.Proposal;
using Entrenate.Application.Coach.GlobalCoach.Context;
using Entrenate.Application.Coach.GlobalCoach.Orchestration;
using Entrenate.Application.Coach.GlobalCoach.Persistence;
using Entrenate.Application.Coach.GlobalCoach.Proposals;
using Entrenate.Application.Coach.GlobalCoach.Voice;
using Entrenate.Application.Coach.LiveCoach.Actions;
using Entrenate.Application.Coach.LiveCoach.Context;
using Entrenate.Application.Coach.LiveCoach.Prompt;
using Entrenate.Application.Coach.LiveCoach.Routing;
using Entrenate.Application.Coach.LiveCoach.Tools;
using Entrenate.Application.Coach.RoutinePlanner.Proposal;
using Entrenate.Application.Common.Behaviors;
using FluentValidation;
using Microsoft.Extensions.DependencyInjection;

namespace Entrenate.Application
{
    public static class DependencyInjection
    {
        public static IServiceCollection AddApplication(
            this IServiceCollection services)
        {
            services.AddMediatR(configuration =>
            {
                configuration.RegisterServicesFromAssembly(
                    typeof(DependencyInjection).Assembly);

                configuration.AddOpenBehavior(
                    typeof(ValidationBehavior<,>));
            });

            services.AddValidatorsFromAssembly(
                typeof(DependencyInjection).Assembly);

            services.AddScoped<RoutinePlannerProposalGenerator>();
            services.AddScoped<SessionAdaptationProposalGenerator>();

            // Global Coach (03.B.1 Context + 03.B.2 Persistence + 03.B.3 Read-Only + 03.B.4 Proposals)
            services.AddScoped<IGlobalCoachContextBuilder, GlobalCoachContextBuilder>();
            services.AddScoped<IGlobalCoachConversationService, GlobalCoachConversationService>();
            services.AddScoped<IGlobalCoachProposalService, GlobalCoachProposalService>();
            services.AddScoped<IGlobalCoachEntityResolver, GlobalCoachEntityResolver>();
            services.AddScoped<IGlobalCoachIntentRouter, GlobalCoachIntentRouter>();
            services.AddScoped<IGlobalCoachCapabilityDispatcher, GlobalCoachCapabilityDispatcher>();
            services.AddScoped<IGlobalCoachResponseComposer, GlobalCoachResponseComposer>();
            services.AddScoped<IGlobalCoachOrchestrator, GlobalCoachOrchestrator>();
            services.AddScoped<IGlobalCoachVoiceService, GlobalCoachVoiceService>();

            // Live Coach
            services.AddScoped<ILiveCoachContextBuilder, LiveCoachContextBuilder>();
            services.AddScoped<ILiveCoachToolRegistry, LiveCoachToolRegistry>();
            services.AddScoped<ILiveCoachIntentRouter, LiveCoachIntentRouter>();
            services.AddScoped<ILiveCoachPromptBuilder, LiveCoachPromptBuilder>();
            services.AddScoped<ILiveCoachSetActionExtractor, LiveCoachSetActionExtractor>();
            services.AddScoped<ILiveCoachPendingActionExecutor, LiveCoachPendingActionExecutor>();

            return services;
        }
    }
}
