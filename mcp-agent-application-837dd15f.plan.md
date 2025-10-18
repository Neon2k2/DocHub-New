<!-- 837dd15f-861b-4743-bd89-d85bf6886f67 1d89b48e-34cc-4d65-8a55-b85fa357eef1 -->
# MCP-Based DocHub AI Agent Application

## Architecture Overview

Build a standalone application with:

- **Python Backend**: MCP server + FastAPI for REST APIs + Business logic
- **React Frontend**: Chat interface for user interaction
- **MCP Integration**: Agent communicates with LLM and exposes DocHub tools/resources
- **Authentication**: JWT-based auth, agent acts on behalf of authenticated users
- **File System Access**: Agent can read files from user's local system

## Technology Stack

### Backend (Python)

- **MCP Server**: `modelcontextprotocol/python-sdk` for MCP implementation
- **Web Framework**: FastAPI for REST APIs and WebSocket support
- **Database**: PostgreSQL (same as existing DocHub)
- **ORM**: SQLAlchemy for database operations
- **Email**: SendGrid Python SDK
- **Document Processing**: python-docx, openpyxl for document/Excel manipulation
- **Authentication**: PyJWT for token management

### Frontend (React)

- **Framework**: React 18 with TypeScript
- **Build Tool**: Vite
- **UI Components**: Tailwind CSS + shadcn/ui for modern chat interface
- **State Management**: React Context + TanStack Query for data fetching
- **WebSocket**: Socket.io-client for real-time chat
- **File Upload**: React Dropzone for drag-and-drop file handling

## Application Structure

```
dochub-agent/
├── backend/
│   ├── app/
│   │   ├── main.py                    # FastAPI application entry
│   │   ├── config.py                  # Configuration management
│   │   ├── database.py                # Database connection
│   │   ├── auth/
│   │   │   ├── middleware.py          # Auth middleware
│   │   │   ├── jwt_handler.py         # JWT operations
│   │   │   └── dependencies.py        # Auth dependencies
│   │   ├── mcp/
│   │   │   ├── server.py              # MCP server implementation
│   │   │   ├── tools.py               # MCP tools definitions
│   │   │   ├── resources.py           # MCP resources
│   │   │   └── prompts.py             # MCP prompts
│   │   ├── services/
│   │   │   ├── email_service.py       # Email operations
│   │   │   ├── document_service.py    # Document generation
│   │   │   ├── excel_service.py       # Excel processing
│   │   │   ├── user_service.py        # User management
│   │   │   ├── file_service.py        # File system access
│   │   │   └── agent_service.py       # AI agent orchestration
│   │   ├── models/
│   │   │   ├── user.py                # User model
│   │   │   ├── email_job.py           # Email job model
│   │   │   ├── document.py            # Document model
│   │   │   └── conversation.py        # Chat history model
│   │   ├── routers/
│   │   │   ├── auth.py                # Auth endpoints
│   │   │   ├── chat.py                # Chat endpoints
│   │   │   ├── files.py               # File upload/download
│   │   │   └── health.py              # Health check
│   │   └── utils/
│   │       ├── file_utils.py          # File handling utilities
│   │       └── llm_client.py          # LLM API client
│   ├── requirements.txt
│   └── .env.example
├── frontend/
│   ├── src/
│   │   ├── App.tsx
│   │   ├── main.tsx
│   │   ├── components/
│   │   │   ├── chat/
│   │   │   │   ├── ChatInterface.tsx  # Main chat UI
│   │   │   │   ├── MessageList.tsx    # Message display
│   │   │   │   ├── InputBox.tsx       # User input
│   │   │   │   ├── FileAttachment.tsx # File upload UI
│   │   │   │   └── TaskProgress.tsx   # Task status display
│   │   │   ├── auth/
│   │   │   │   ├── LoginForm.tsx
│   │   │   │   └── ProtectedRoute.tsx
│   │   │   └── common/
│   │   │       ├── Layout.tsx
│   │   │       └── Sidebar.tsx
│   │   ├── contexts/
│   │   │   ├── AuthContext.tsx
│   │   │   └── ChatContext.tsx
│   │   ├── services/
│   │   │   ├── api.ts                 # API client
│   │   │   ├── auth.ts                # Auth service
│   │   │   ├── chat.ts                # Chat service
│   │   │   └── websocket.ts           # WebSocket connection
│   │   ├── hooks/
│   │   │   ├── useAuth.ts
│   │   │   ├── useChat.ts
│   │   │   └── useFileUpload.ts
│   │   └── types/
│   │       ├── auth.ts
│   │       ├── chat.ts
│   │       └── files.ts
│   ├── package.json
│   └── vite.config.ts
└── README.md
```

## MCP Server Design

### Tools (Agent Actions)

The MCP server will expose these tools for the agent:

1. **send_bulk_emails**

   - Input: employee_list (file or data), letter_type, subject, content, attachments
   - Action: Process employee data, generate letters, send emails
   - Output: Job status, success/failure counts

2. **generate_documents**

   - Input: template_id, employee_data (Excel file), signature (optional)
   - Action: Generate personalized documents from template
   - Output: Generated document IDs, download links

3. **upload_excel_data**

   - Input: file_path, letter_type
   - Action: Parse Excel, create dynamic table, validate data
   - Output: Upload ID, parsed employee count, field mapping

4. **get_email_status**

   - Input: job_id (optional), date_range
   - Action: Query email job statuses
   - Output: Email delivery statistics, failed emails

5. **create_user**

   - Input: user details (name, email, role, department)
   - Action: Create new user account
   - Output: User ID, credentials

6. **manage_templates**

   - Input: action (list/upload/delete), template_file
   - Action: Template management operations
   - Output: Available templates or operation status

7. **read_local_file**

   - Input: file_path
   - Action: Read file from user's local system (with permission)
   - Output: File content/metadata

8. **get_insights**

   - Input: metric_type, time_range, filters
   - Action: Generate analytics and insights
   - Output: Charts data, statistics

### Resources (Data Access)

1. **users**: List of users with roles and permissions
2. **templates**: Available document templates
3. **letter_types**: Available letter type definitions
4. **recent_emails**: Recent email job history
5. **system_status**: System health and configuration

### Prompts (Agent Behavior)

1. **task_executor**: Main prompt for task execution
2. **data_validator**: Validate user-provided data
3. **error_handler**: Handle and explain errors to users
4. **suggestion_provider**: Suggest next actions

## Core Workflows

### Example 1: Send Experience Letters

**User**: "Send experience letters to these 50 employees" (uploads Excel)

**Agent Flow**:

1. Acknowledge file upload
2. Call `read_local_file` to read Excel data
3. Call `upload_excel_data` to parse and validate
4. Retrieve available templates using `manage_templates`
5. Ask user to confirm template and email content
6. Call `generate_documents` to create personalized letters
7. Call `send_bulk_emails` to send emails with attachments
8. Poll `get_email_status` and provide real-time updates
9. Summarize results (X sent, Y failed, with details)

### Example 2: Create Users from List

**User**: "Create user accounts for these new employees" (uploads CSV)

**Agent Flow**:

1. Read and parse CSV file
2. Validate required fields (name, email, role, department)
3. Show preview and ask for confirmation
4. Loop through records, calling `create_user` for each
5. Handle duplicates and errors gracefully
6. Provide summary of created accounts

### Example 3: Generate Reports

**User**: "Show me email statistics for last month"

**Agent Flow**:

1. Call `get_insights` with time range and metrics
2. Format data into human-readable summary
3. Offer to export detailed report
4. Suggest follow-up actions (retry failed emails, etc.)

## Authentication Flow

1. User logs in via React frontend
2. Backend validates credentials against existing DocHub database
3. JWT token issued with user ID and permissions
4. Token stored in frontend (localStorage + HTTP-only cookie)
5. All agent actions include token in requests
6. Backend validates token and impersonates user for operations
7. Audit logs record agent actions on behalf of users

## File System Integration

### Reading Local Files

1. Frontend provides file picker UI
2. User selects file(s) from their system
3. Files uploaded to backend via multipart/form-data
4. Backend stores temporarily and provides file handle
5. Agent can reference uploaded files in tool calls
6. Files cleaned up after processing (or saved if needed)

### Alternative: Direct File System Access (Advanced)

For desktop app version:

- Use Electron wrapper around React app
- MCP server runs locally with file system access
- Agent can directly read files user grants permission to
- More secure, no file upload needed

## Database Schema Additions

New tables needed in PostgreSQL:

1. **conversations**

   - id, user_id, title, created_at, updated_at

2. **messages**

   - id, conversation_id, role (user/assistant/system), content, metadata, created_at

3. **agent_tasks**

   - id, conversation_id, task_type, status, input_data, output_data, started_at, completed_at

4. **file_uploads** (temporary)

   - id, user_id, file_name, file_path, size, mime_type, uploaded_at, expires_at

## Security Considerations

1. **Authentication**: All requests require valid JWT token
2. **Authorization**: Agent respects user roles and permissions
3. **File Validation**: Strict validation of uploaded files (type, size, content)
4. **Rate Limiting**: Prevent abuse of agent and email sending
5. **Audit Logging**: Log all agent actions with user context
6. **Data Sanitization**: Prevent SQL injection, XSS in user inputs
7. **File Cleanup**: Automatic deletion of temporary files
8. **Secrets Management**: Environment variables for API keys

## LLM Integration

The agent uses an LLM (e.g., OpenAI GPT-4, Claude, or local LLM) to:

- Understand user intent
- Decide which MCP tools to call
- Format responses naturally
- Handle errors gracefully

MCP protocol allows the LLM to:

1. Receive tool definitions from MCP server
2. Call tools with proper parameters
3. Process tool results
4. Chain multiple tool calls for complex tasks

## Real-Time Updates

Use WebSocket for:

- Streaming agent responses
- Live task progress updates
- Email delivery status notifications
- File upload progress

## Error Handling

1. **Validation Errors**: Clear messages about what's wrong with input
2. **Processing Errors**: Explain failures, suggest solutions
3. **Partial Failures**: In bulk operations, report successes and failures separately
4. **Retry Logic**: Automatic retries for transient failures
5. **Graceful Degradation**: If one tool fails, suggest alternatives

## Deployment

### Development

- Backend: `uvicorn app.main:app --reload`
- Frontend: `npm run dev`
- Database: Docker PostgreSQL container

### Production

- **Backend**: Docker container with Gunicorn + Uvicorn workers
- **Frontend**: Static build served via Nginx or CDN
- **Database**: Managed PostgreSQL (AWS RDS, Azure Database)
- **File Storage**: S3 or Azure Blob for uploaded files
- **Monitoring**: Application logs, error tracking (Sentry)

## Migration from Existing DocHub

The new agent app:

- Uses the **same PostgreSQL database** as existing DocHub.ER
- Reads from existing tables (Users, EmailJobs, DocumentTemplates, etc.)
- Writes using the same schemas
- Can coexist with traditional UI
- Users can choose between UI or agent interface

## Future Enhancements

1. **Voice Input**: Speech-to-text for commands
2. **Multi-language**: Support for multiple languages
3. **Scheduled Tasks**: "Send birthday emails every month"
4. **Smart Suggestions**: AI learns user patterns
5. **Mobile App**: React Native version
6. **Slack/Teams Integration**: Use agent in workplace chat tools
7. **Advanced Analytics**: Predictive insights using ML

---

## Implementation Phases

### Phase 1: Core Infrastructure

- Set up Python FastAPI backend
- Implement MCP server with basic tools
- Create React chat interface
- Database integration with existing DocHub DB
- Authentication system

### Phase 2: Essential Tools

- Implement email sending tool
- Document generation tool
- Excel processing tool
- File upload and management

### Phase 3: Advanced Features

- Real-time WebSocket updates
- Analytics and insights tools
- User management tools
- Template management

### Phase 4: Polish & Deploy

- Error handling and validation
- Security hardening
- Performance optimization
- Testing and documentation
- Production deployment

### To-dos

- [ ] Initialize project structure for backend (Python/FastAPI) and frontend (React/Vite)
- [ ] Install and configure MCP Python SDK, create basic MCP server with sample tool
- [ ] Set up SQLAlchemy models for new tables (conversations, messages, agent_tasks) and connect to existing DocHub database
- [ ] Implement JWT authentication system that integrates with existing DocHub user table
- [ ] Create file upload endpoints and local file reading capability for agent
- [ ] Implement MCP tools for email operations (send_bulk_emails, get_email_status)
- [ ] Implement MCP tools for document generation and Excel processing
- [ ] Implement MCP tools for user management and templates
- [ ] Build React chat UI with message display, input box, and file attachments
- [ ] Set up WebSocket for real-time chat and task progress updates
- [ ] Integrate LLM client (OpenAI/Claude) with MCP server for agent orchestration
- [ ] Write tests for critical paths and end-to-end agent workflows
- [ ] Create Docker configs and deploy to production environment